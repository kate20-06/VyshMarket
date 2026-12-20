namespace OrdersService.Domain;

public enum OrderStatus { NEW, FINISHED, CANCELLED }

public sealed record Order(Guid Id, Guid UserId, decimal Amount, string Description, OrderStatus Status);
public sealed record CreateOrderRequest(Guid UserId, decimal Amount, string Description);
