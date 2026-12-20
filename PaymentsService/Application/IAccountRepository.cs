using PaymentsService.Domain;

namespace PaymentsService.Application;

public interface IAccountRepository
{
    Task<Account?> CreateAsync(Guid userId, CancellationToken ct);
    Task<Account?> DepositAsync(Guid userId, decimal amount, CancellationToken ct);
    Task<Account?> GetAsync(Guid userId, CancellationToken ct);
}
