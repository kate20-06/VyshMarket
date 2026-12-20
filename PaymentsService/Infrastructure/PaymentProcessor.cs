using Contracts;
using Messaging;
using Npgsql;
using PaymentsService.Application;

namespace PaymentsService.Infrastructure;

public sealed class PaymentProcessor(NpgsqlDataSource source) : IPaymentProcessor
{
    public async Task ProcessAsync(PaymentRequested request, CancellationToken ct)
    {
        if (request.MessageId == Guid.Empty || request.OrderId == Guid.Empty ||
            request.UserId == Guid.Empty || !Money.IsValid(request.Amount))
            throw new InvalidDataException("Некорректный запрос на оплату.");

        await using var connection = await source.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        if (!await RegisterMessageAsync(connection, transaction, request.MessageId, ct))
        {
            await transaction.CommitAsync(ct);
            return;
        }

        if (!await ReservePaymentAsync(connection, transaction, request, ct))
        {
            await transaction.CommitAsync(ct);
            return;
        }

        bool success = await DebitAsync(connection, transaction, request, ct);
        if (success)
        {
            await using var cmd = new NpgsqlCommand(
                "UPDATE payments SET success = true WHERE order_id = @orderId", connection, transaction);
            cmd.Parameters.AddWithValue("orderId", request.OrderId);
            await cmd.ExecuteNonQueryAsync(ct);
        }

        var result = new PaymentCompleted(Guid.NewGuid(), request.OrderId, success);
        await Outbox.AddAsync(connection, transaction, result.MessageId, Subjects.PaymentCompleted, result, ct);
        await transaction.CommitAsync(ct);
    }

    private static async Task<bool> RegisterMessageAsync(NpgsqlConnection connection,
        NpgsqlTransaction transaction, Guid messageId, CancellationToken ct)
    {
        await using var cmd = new NpgsqlCommand("""
            INSERT INTO inbox (message_id) VALUES (@messageId)
            ON CONFLICT (message_id) DO NOTHING
            """, connection, transaction);
        cmd.Parameters.AddWithValue("messageId", messageId);
        return await cmd.ExecuteNonQueryAsync(ct) == 1;
    }

    private static async Task<bool> ReservePaymentAsync(NpgsqlConnection connection,
        NpgsqlTransaction transaction, PaymentRequested request, CancellationToken ct)
    {
        await using var cmd = new NpgsqlCommand("""
            INSERT INTO payments (order_id, user_id, amount, success)
            VALUES (@orderId, @userId, @amount, false)
            ON CONFLICT (order_id) DO NOTHING
            """, connection, transaction);
        cmd.Parameters.AddWithValue("orderId", request.OrderId);
        cmd.Parameters.AddWithValue("userId", request.UserId);
        cmd.Parameters.AddWithValue("amount", request.Amount);
        return await cmd.ExecuteNonQueryAsync(ct) == 1;
    }

    private static async Task<bool> DebitAsync(NpgsqlConnection connection,
        NpgsqlTransaction transaction, PaymentRequested request, CancellationToken ct)
    {
        await using var cmd = new NpgsqlCommand("""
            UPDATE accounts SET balance = balance - @amount
            WHERE user_id = @userId AND balance >= @amount
            """, connection, transaction);
        cmd.Parameters.AddWithValue("userId", request.UserId);
        cmd.Parameters.AddWithValue("amount", request.Amount);
        return await cmd.ExecuteNonQueryAsync(ct) == 1;
    }
}
