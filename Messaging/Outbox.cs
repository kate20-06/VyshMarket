using System.Text.Json;
using Contracts;
using Npgsql;

namespace Messaging;

public sealed record OutboxMessage(Guid Id, string Subject, string Payload);

public static class Outbox
{
    public static async Task AddAsync<T>(NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid id, string subject, T message, CancellationToken ct)
    {
        const string sql = """
            INSERT INTO outbox (id, subject, payload)
            VALUES (@id, @subject, CAST(@payload AS jsonb))
            """;
        await using var cmd = new NpgsqlCommand(sql, connection, transaction);
        cmd.Parameters.AddWithValue("id", id);
        cmd.Parameters.AddWithValue("subject", subject);
        cmd.Parameters.AddWithValue("payload", JsonSerializer.Serialize(message, MessageJson.Options));
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public static async Task<OutboxMessage?> GetPendingAsync(NpgsqlConnection connection,
        NpgsqlTransaction transaction, CancellationToken ct)
    {
        const string sql = """
            SELECT id, subject, payload::text
            FROM outbox WHERE published_at IS NULL
            ORDER BY created_at, id LIMIT 1 FOR UPDATE SKIP LOCKED
            """;
        await using var cmd = new NpgsqlCommand(sql, connection, transaction);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct)
            ? new OutboxMessage(reader.GetGuid(0), reader.GetString(1), reader.GetString(2))
            : null;
    }

    public static async Task MarkPublishedAsync(NpgsqlConnection connection,
        NpgsqlTransaction transaction, Guid id, CancellationToken ct)
    {
        await using var cmd = new NpgsqlCommand(
            "UPDATE outbox SET published_at = now() WHERE id = @id", connection, transaction);
        cmd.Parameters.AddWithValue("id", id);
        await cmd.ExecuteNonQueryAsync(ct);
    }
}
