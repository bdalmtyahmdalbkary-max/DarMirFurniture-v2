using DarMirFurniture.Models;
using DarMirFurniture.ViewModels;

namespace DarMirFurniture.Services;

public interface IOrderService
{
    Task<Order> CreateOrderAsync(string userId, CheckoutViewModel model);
    Task<List<Order>> GetUserOrdersAsync(string userId);
    Task<Order?> GetOrderDetailAsync(int orderId, string? userId = null);
    Task<List<Order>> GetAllOrdersAsync();
    Task UpdateOrderStatusAsync(int orderId, OrderStatus status);

    /// <summary>
    /// Cancels an order instead of deleting it (soft delete). A hard delete
    /// would destroy the OrderItems history and corrupt the sales reports, so
    /// the order is moved to <see cref="OrderStatus.Cancelled"/> and the
    /// reserved stock is returned to the products.
    /// Pass <paramref name="userId"/> to restrict the operation to the owner of
    /// the order (customer self-service), or null to cancel as administrator.
    /// Orders that were already shipped or delivered cannot be cancelled.
    /// </summary>
    Task<OperationResult> CancelOrderAsync(int orderId, string? userId);

    Task<int> GetTotalOrdersAsync();
    Task<decimal> GetTotalSalesAsync();
}