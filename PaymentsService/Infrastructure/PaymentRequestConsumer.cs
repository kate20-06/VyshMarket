using Contracts;
using Messaging;
using PaymentsService.Application;

namespace PaymentsService.Infrastructure;

public sealed class PaymentRequestConsumer(JetStreamBroker broker, IPaymentProcessor processor,
    ILogger<PaymentRequestConsumer> logger)
    : MessageConsumer<PaymentRequested>(broker, logger, Subjects.RequestsStream,
        Subjects.PaymentRequested, Subjects.PaymentWorker)
{
    protected override Task HandleAsync(PaymentRequested request, CancellationToken ct) =>
        processor.ProcessAsync(request, ct);
}
