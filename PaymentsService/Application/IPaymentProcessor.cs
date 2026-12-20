using Contracts;

namespace PaymentsService.Application;

public interface IPaymentProcessor
{
    Task ProcessAsync(PaymentRequested request, CancellationToken ct);
}
