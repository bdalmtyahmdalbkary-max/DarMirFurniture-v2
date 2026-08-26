using DarMirFurniture.Data;
using DarMirFurniture.Models;
using DarMirFurniture.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DarMirFurniture.Services;

/// <summary>
/// Builds the admin dashboard and the sales / product / customer reports.
/// All aggregations are written so that Entity Framework Core can translate
/// them into SQL (no client-side nested aggregates inside GroupBy).
/// </summary>
public class ReportService : IReportService
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public ReportService(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public async Task<DashboardViewModel> GetDashboardAsync()
    {
        var customers = await _userManager.GetUsersInRoleAsync("Customer");

        return new DashboardViewModel
        {
            TotalProducts = await _context.Products.CountAsync(),
            TotalCustomers = customers.Count,
            TotalOrders = await _context.Orders.CountAsync(),
            TotalSales = await _context.Orders
                .Where(o => o.Status != OrderStatus.Cancelled)
                .SumAsync(o => (decimal?)o.Total) ?? 0m,
            PendingOrders = await _context.Orders.CountAsync(o => o.Status == OrderStatus.Pending),
            DeliveredOrders = await _context.Orders.CountAsync(o => o.Status == OrderStatus.Delivered),
            LowStockProducts = await _context.Products.CountAsync(p => p.StockQuantity <= p.ReorderLevel),
            TotalCategories = await _context.Categories.CountAsync(),
            TotalReviews = await _context.Reviews.CountAsync(),
            RecentOrders = await _context.Orders
                .OrderByDescending(o => o.OrderDate)
                .Take(10)
                .Select(o => new RecentOrderViewModel
                {
                    Id = o.Id,
                    OrderNumber = o.OrderNumber,
                    CustomerName = o.FullName,
                    Total = o.Total,
                    Status = o.Status.ToString(),
                    OrderDate = o.OrderDate
                })
                .ToListAsync(),
            TopProducts = await GetTopProductsAsync(5)
        };
    }

    public async Task<SalesReportViewModel> GetSalesReportAsync(DateTime? startDate = null, DateTime? endDate = null)
    {
        var query = _context.Orders.Where(o => o.Status != OrderStatus.Cancelled);

        if (startDate.HasValue)
        {
            query = query.Where(o => o.OrderDate >= startDate.Value.Date);
        }

        if (endDate.HasValue)
        {
            // Include the whole end day, not only midnight.
            var inclusiveEnd = endDate.Value.Date.AddDays(1);
            query = query.Where(o => o.OrderDate < inclusiveEnd);
        }

        var orders = await query
            .Select(o => new { o.Total, o.OrderDate })
            .ToListAsync();

        return new SalesReportViewModel
        {
            TotalSales = orders.Sum(o => o.Total),
            TotalOrders = orders.Count,
            AverageOrderValue = orders.Count > 0 ? orders.Average(o => o.Total) : 0,
            StartDate = startDate,
            EndDate = endDate,
            SalesByDate = orders
                .GroupBy(o => o.OrderDate.Date)
                .Select(g => new SalesByDateViewModel
                {
                    Date = g.Key,
                    Sales = g.Sum(o => o.Total),
                    OrderCount = g.Count()
                })
                .OrderByDescending(x => x.Date)
                .ToList()
        };
    }

    public async Task<ProductReportViewModel> GetProductReportAsync()
    {
        return new ProductReportViewModel
        {
            BestSellingProducts = await GetTopProductsAsync(10),

            // Aggregating from the Categories side keeps the query translatable.
            PopularCategories = await _context.Categories
                .Select(c => new CategorySalesViewModel
                {
                    CategoryName = c.Name,
                    ProductCount = c.Products.Count,
                    TotalSold = c.Products
                        .SelectMany(p => p.OrderItems)
                        .Sum(oi => (int?)oi.Quantity) ?? 0
                })
                .OrderByDescending(x => x.TotalSold)
                .ThenBy(x => x.CategoryName)
                .ToListAsync(),

            LowStockProducts = await _context.Products
                .Where(p => p.StockQuantity <= p.ReorderLevel)
                .OrderBy(p => p.StockQuantity)
                .Select(p => new LowStockViewModel
                {
                    ProductId = p.Id,
                    ProductName = p.Name,
                    CurrentStock = p.StockQuantity,
                    ReorderLevel = p.ReorderLevel
                })
                .ToListAsync(),

            TotalAvailableProducts = await _context.Products.CountAsync(p => p.IsAvailable),
            TotalUnavailableProducts = await _context.Products.CountAsync(p => !p.IsAvailable)
        };
    }

    public async Task<CustomerReportViewModel> GetCustomerReportAsync()
    {
        var customers = await _userManager.GetUsersInRoleAsync("Customer");

        // Step 1: aggregate order totals per user in SQL.
        var totals = await _context.Orders
            .Where(o => o.Status != OrderStatus.Cancelled)
            .GroupBy(o => o.UserId)
            .Select(g => new
            {
                UserId = g.Key,
                OrderCount = g.Count(),
                TotalSpent = g.Sum(o => o.Total)
            })
            .OrderByDescending(x => x.TotalSpent)
            .Take(10)
            .ToListAsync();

        // Step 2: resolve the user details for those ids.
        var userIds = totals.Select(t => t.UserId).ToList();
        var users = await _context.Users
            .Where(u => userIds.Contains(u.Id))
            .Select(u => new { u.Id, u.FirstName, u.LastName, u.Email })
            .ToListAsync();

        var topCustomers = totals
            .Select(t =>
            {
                var user = users.FirstOrDefault(u => u.Id == t.UserId);
                return new CustomerOrderViewModel
                {
                    CustomerId = t.UserId,
                    CustomerName = user != null
                        ? $"{user.FirstName} {user.LastName}".Trim()
                        : "Unknown customer",
                    Email = user?.Email ?? string.Empty,
                    OrderCount = t.OrderCount,
                    TotalSpent = t.TotalSpent
                };
            })
            .ToList();

        return new CustomerReportViewModel
        {
            TotalCustomers = customers.Count,
            TopCustomers = topCustomers,
            RecentCustomers = customers
                .OrderByDescending(c => c.CreatedAt)
                .Take(10)
                .Select(c => new RecentCustomerViewModel
                {
                    Id = c.Id,
                    Name = $"{c.FirstName} {c.LastName}",
                    Email = c.Email ?? string.Empty,
                    JoinedDate = c.CreatedAt
                })
                .ToList()
        };
    }

    /// <summary>
    /// Best selling products aggregated from the order items (junction table
    /// between Orders and Products).
    /// </summary>
    private async Task<List<TopProductViewModel>> GetTopProductsAsync(int count)
    {
        return await _context.OrderItems
            .GroupBy(oi => new { oi.ProductId, oi.ProductName })
            .Select(g => new TopProductViewModel
            {
                Id = g.Key.ProductId,
                Name = g.Key.ProductName,
                TotalSold = g.Sum(x => x.Quantity),
                Revenue = g.Sum(x => x.Subtotal)
            })
            .OrderByDescending(x => x.TotalSold)
            .Take(count)
            .ToListAsync();
    }
}