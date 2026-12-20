using Contracts;
using OrdersService.Domain;

namespace OrdersService.Application;

public interface IOrderRepository
{
    Task CreateAsync(Order order, CancellationToken ct);
    Task<IReadOnlyList<Order>> ListAsync(Guid userId, CancellationToken ct);
    Task<Order?> GetAsync(Guid userId, Guid orderId, CancellationToken ct);
    Task ApplyPaymentResultAsync(PaymentCompleted result, CancellationToken ct);
}
