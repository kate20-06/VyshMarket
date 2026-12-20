using OrdersService.Domain;

namespace OrdersService.Application;

public sealed class OrderService(IOrderRepository repository)
{
    public async Task<Order> CreateAsync(CreateOrderRequest request, CancellationToken ct)
    {
        var order = new Order(Guid.NewGuid(), request.UserId, request.Amount,
            request.Description.Trim(), OrderStatus.NEW);
        await repository.CreateAsync(order, ct);
        return order;
    }

    public Task<IReadOnlyList<Order>> ListAsync(Guid userId, CancellationToken ct) =>
        repository.ListAsync(userId, ct);

    public Task<Order?> GetAsync(Guid userId, Guid orderId, CancellationToken ct) =>
        repository.GetAsync(userId, orderId, ct);
}
