using Contracts;
using Messaging;
using OrdersService.Application;

namespace OrdersService.Infrastructure;

public sealed class PaymentResultConsumer(JetStreamBroker broker, IOrderRepository repository,
    ILogger<PaymentResultConsumer> logger)
    : MessageConsumer<PaymentCompleted>(broker, logger, Subjects.ResultsStream,
        Subjects.PaymentCompleted, Subjects.OrderWorker)
{
    protected override Task HandleAsync(PaymentCompleted result, CancellationToken ct) =>
        repository.ApplyPaymentResultAsync(result, ct);
}
