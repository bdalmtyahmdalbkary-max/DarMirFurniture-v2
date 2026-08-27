using System.Security.Cryptography;
using DarMirFurniture.Data;
using DarMirFurniture.Models;
using DarMirFurniture.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace DarMirFurniture.Services;

public class OrderService : IOrderService
{
    private readonly ApplicationDbContext _context;
    private readonly ICartService _cartService;

    public OrderService(ApplicationDbContext context, ICartService cartService)
    {
        _context = context;
        _cartService = cartService;
    }

    public async Task<Order> CreateOrderAsync(string userId, CheckoutViewModel model)
    {
        var cart = await _cartService.GetOrCreateCartAsync(userId);

        if (!cart.CartItems.Any())
            throw new InvalidOperationException("Cart is empty");

        // Validate inventory for all items
        foreach (var item in cart.CartItems)
        {
            var product = await _context.Products.FirstOrDefaultAsync(p => p.Id == item.ProductId);
            if (product == null || product.StockQuantity < item.Quantity)
                throw new InvalidOperationException($"Insufficient stock for product: {item.Product.Name}");
        }

        var subtotal = cart.CartItems.Sum(ci => ci.Subtotal);
        var shippingCost = subtotal >= 5000 ? 0 : 50m;

        var order = new Order
        {
            UserId = userId,
            OrderNumber = await GenerateUniqueOrderNumberAsync(),
            FullName = model.FullName,
            Phone = model.Phone,
            City = model.City,
            Address = model.Address,
            ShippingAddress = model.ShippingAddress,
            Notes = model.Notes,
            Subtotal = subtotal,
            ShippingCost = shippingCost,
            Total = subtotal + shippingCost,
            Status = OrderStatus.Pending,
            OrderDate = DateTime.UtcNow
        };

        _context.Orders.Add(order);

        // The unique index on OrderNumber is the final guarantee. On the very
        // unlikely collision a new number is generated and the insert retried.
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await _context.SaveChangesAsync();
                break;
            }
            catch (DbUpdateException) when (attempt < 3)
            {
                order.OrderNumber = await GenerateUniqueOrderNumberAsync();
            }
        }

        // Create order items and reduce stock
        foreach (var cartItem in cart.CartItems)
        {
            var orderItem = new OrderItem
            {
                OrderId = order.Id,
                ProductId = cartItem.ProductId,
                ProductName = cartItem.Product.Name,
                Quantity = cartItem.Quantity,
                UnitPrice = cartItem.UnitPrice,
                Subtotal = cartItem.Subtotal
            };
            _context.OrderItems.Add(orderItem);

            // Reduce stock
            var product = await _context.Products.FirstOrDefaultAsync(p => p.Id == cartItem.ProductId);
            if (product != null)
            {
                product.StockQuantity -= cartItem.Quantity;
                product.UpdatedAt = DateTime.UtcNow;
            }
        }

        await _context.SaveChangesAsync();

        // Clear cart
        await _cartService.ClearCartAsync(userId);

        return order;
    }

    public async Task<List<Order>> GetUserOrdersAsync(string userId)
    {
        return await _context.Orders
            .Where(o => o.UserId == userId)
            .Include(o => o.OrderItems)
            .OrderByDescending(o => o.OrderDate)
            .ToListAsync();
    }

    public async Task<Order?> GetOrderDetailAsync(int orderId, string? userId = null)
    {
        var query = _context.Orders
            .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.Product)
                    .ThenInclude(p => p.ProductImages)
            .Include(o => o.User)
            .AsQueryable();

        if (!string.IsNullOrEmpty(userId))
            query = query.Where(o => o.UserId == userId);

        return await query.FirstOrDefaultAsync(o => o.Id == orderId);
    }

    public async Task<List<Order>> GetAllOrdersAsync()
    {
        return await _context.Orders
            .Include(o => o.User)
            .Include(o => o.OrderItems)
            .OrderByDescending(o => o.OrderDate)
            .ToListAsync();
    }

    public async Task UpdateOrderStatusAsync(int orderId, OrderStatus status)
    {
        // Cancelling through the status dropdown must also restore the stock,
        // so the dedicated cancel routine is reused for that transition.
        if (status == OrderStatus.Cancelled)
        {
            await CancelOrderAsync(orderId, null);
            return;
        }

        var order = await _context.Orders.FindAsync(orderId);
        if (order != null)
        {
            order.Status = status;
            order.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
        }
    }

    /// <inheritdoc />
    public async Task<OperationResult> CancelOrderAsync(int orderId, string? userId)
    {
        // Load the items so the reserved stock can be returned to the products.
        var order = await _context.Orders
            .Include(o => o.OrderItems)
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (order == null)
        {
            return OperationResult.Fail("الطلب غير موجود.");
        }

        // Ownership check: a customer may only cancel their own order. This
        // prevents an IDOR attack through a guessed order id.
        if (!string.IsNullOrEmpty(userId) && order.UserId != userId)
        {
            return OperationResult.Fail("لا تملك صلاحية إلغاء هذا الطلب.");
        }

        if (order.Status == OrderStatus.Cancelled)
        {
            return OperationResult.Fail("هذا الطلب ملغى بالفعل.");
        }

        if (order.Status is OrderStatus.Shipped or OrderStatus.Delivered)
        {
            return OperationResult.Fail(
                "لا يمكن إلغاء طلب تم شحنه أو تسليمه. يرجى التواصل مع خدمة العملاء.");
        }

        // Return the reserved quantities to the catalogue.
        var productIds = order.OrderItems.Select(oi => oi.ProductId).Distinct().ToList();
        var products = await _context.Products
            .Where(p => productIds.Contains(p.Id))
            .ToListAsync();

        foreach (var item in order.OrderItems)
        {
            var product = products.FirstOrDefault(p => p.Id == item.ProductId);
            if (product != null)
            {
                product.StockQuantity += item.Quantity;
                product.UpdatedAt = DateTime.UtcNow;
            }
        }

        // Soft delete: the order and its items stay in the database so the
        // history and the reports remain complete.
        order.Status = OrderStatus.Cancelled;
        order.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return OperationResult.Ok($"تم إلغاء الطلب {order.OrderNumber} وإرجاع الكميات إلى المخزون.");
    }

    public async Task<int> GetTotalOrdersAsync()
    {
        return await _context.Orders.CountAsync();
    }

    public async Task<decimal> GetTotalSalesAsync()
    {
        return await _context.Orders
            .Where(o => o.Status != OrderStatus.Cancelled)
            .SumAsync(o => o.Total);
    }

    /// <summary>
    /// Builds a human friendly order number that is guaranteed to be unique.
    /// A cryptographically strong random suffix is used instead of a new
    /// <see cref="Random"/> instance (which repeats itself when several orders
    /// are created within the same millisecond), and the candidate is verified
    /// against the database before being returned.
    /// </summary>
    private async Task<string> GenerateUniqueOrderNumberAsync()
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            var suffix = RandomNumberGenerator.GetInt32(100000, 1000000);
            var candidate = $"DM{DateTime.UtcNow:yyMMdd}{suffix}";

            var exists = await _context.Orders.AnyAsync(o => o.OrderNumber == candidate);
            if (!exists)
            {
                return candidate;
            }
        }

        // Deterministic fallback: a millisecond precision suffix cannot
        // realistically collide, and the unique index still protects the data.
        return $"DM{DateTime.UtcNow:yyMMddHHmmssfff}";
    }
}