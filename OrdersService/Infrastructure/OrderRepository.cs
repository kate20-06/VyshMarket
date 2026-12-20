using Contracts;
using Messaging;
using Npgsql;
using OrdersService.Application;
using OrdersService.Domain;

namespace OrdersService.Infrastructure;

public sealed class OrderRepository(NpgsqlDataSource source) : IOrderRepository
{
    public async Task CreateAsync(Order order, CancellationToken ct)
    {
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await using var cmd = new NpgsqlCommand("""
            INSERT INTO orders (id, user_id, amount, description, status)
            VALUES (@id, @userId, @amount, @description, 'NEW')
            """, connection, transaction);
        cmd.Parameters.AddWithValue("id", order.Id);
        cmd.Parameters.AddWithValue("userId", order.UserId);
        cmd.Parameters.AddWithValue("amount", order.Amount);
        cmd.Parameters.AddWithValue("description", order.Description);
        await cmd.ExecuteNonQueryAsync(ct);
        var message = new PaymentRequested(Guid.NewGuid(), order.Id, order.UserId, order.Amount);
        await Outbox.AddAsync(connection, transaction, message.MessageId, Subjects.PaymentRequested, message, ct);
        await transaction.CommitAsync(ct);
    }

    public async Task<IReadOnlyList<Order>> ListAsync(Guid userId, CancellationToken ct)
    {
        await using var cmd = source.CreateCommand("""
            SELECT id, user_id, amount, description, status
            FROM orders WHERE user_id = @userId ORDER BY id
            """);
        cmd.Parameters.AddWithValue("userId", userId);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        var orders = new List<Order>();
        while (await reader.ReadAsync(ct))
            orders.Add(ReadOrder(reader));
        return orders;
    }

    public async Task<Order?> GetAsync(Guid userId, Guid orderId, CancellationToken ct)
    {
        await using var cmd = source.CreateCommand("""
            SELECT id, user_id, amount, description, status
            FROM orders WHERE id = @id AND user_id = @userId
            """);
        cmd.Parameters.AddWithValue("id", orderId);
        cmd.Parameters.AddWithValue("userId", userId);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? ReadOrder(reader) : null;
    }

    public async Task ApplyPaymentResultAsync(PaymentCompleted result, CancellationToken ct)
    {
        await using var cmd = source.CreateCommand("""
            UPDATE orders SET status = @status WHERE id = @id AND status = 'NEW'
            """);
        cmd.Parameters.AddWithValue("id", result.OrderId);
        cmd.Parameters.AddWithValue("status", result.Success ? "FINISHED" : "CANCELLED");
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static Order ReadOrder(NpgsqlDataReader reader) =>
        new(reader.GetGuid(0), reader.GetGuid(1), reader.GetDecimal(2), reader.GetString(3),
            Enum.Parse<OrderStatus>(reader.GetString(4)));
}
