using Npgsql;
using PaymentsService.Application;
using PaymentsService.Domain;

namespace PaymentsService.Infrastructure;

public sealed class AccountRepository(NpgsqlDataSource source) : IAccountRepository
{
    public async Task<Account?> CreateAsync(Guid userId, CancellationToken ct)
    {
        await using var cmd = source.CreateCommand("""
            INSERT INTO accounts (user_id) VALUES (@userId)
            ON CONFLICT (user_id) DO NOTHING RETURNING balance
            """);
        cmd.Parameters.AddWithValue("userId", userId);
        return await ReadBalanceAsync(cmd, userId, ct);
    }

    public async Task<Account?> DepositAsync(Guid userId, decimal amount, CancellationToken ct)
    {
        await using var cmd = source.CreateCommand("""
            UPDATE accounts SET balance = balance + @amount
            WHERE user_id = @userId RETURNING balance
            """);
        cmd.Parameters.AddWithValue("userId", userId);
        cmd.Parameters.AddWithValue("amount", amount);
        return await ReadBalanceAsync(cmd, userId, ct);
    }

    public async Task<Account?> GetAsync(Guid userId, CancellationToken ct)
    {
        await using var cmd = source.CreateCommand("SELECT balance FROM accounts WHERE user_id = @userId");
        cmd.Parameters.AddWithValue("userId", userId);
        return await ReadBalanceAsync(cmd, userId, ct);
    }

    private static async Task<Account?> ReadBalanceAsync(NpgsqlCommand cmd, Guid userId, CancellationToken ct)
    {
        var result = await cmd.ExecuteScalarAsync(ct);
        return result is decimal balance ? new Account(userId, balance) : null;
    }
}
