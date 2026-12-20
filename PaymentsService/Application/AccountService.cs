using PaymentsService.Domain;

namespace PaymentsService.Application;

public sealed class AccountService(IAccountRepository repository)
{
    public Task<Account?> CreateAsync(Guid userId, CancellationToken ct) =>
        repository.CreateAsync(userId, ct);

    public Task<Account?> DepositAsync(Guid userId, decimal amount, CancellationToken ct) =>
        repository.DepositAsync(userId, amount, ct);

    public Task<Account?> GetAsync(Guid userId, CancellationToken ct) =>
        repository.GetAsync(userId, ct);
}
