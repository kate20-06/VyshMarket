using System.Text.Json;

namespace Contracts;

public sealed record PaymentRequested(Guid MessageId, Guid OrderId, Guid UserId, decimal Amount);
public sealed record PaymentCompleted(Guid MessageId, Guid OrderId, bool Success);

public static class Subjects
{
    public const string PaymentRequested = "payment.requested";
    public const string PaymentCompleted = "payment.completed";
    public const string RequestsStream = "PAYMENT_REQUESTS";
    public const string ResultsStream = "PAYMENT_RESULTS";
    public const string PaymentWorker = "payment-worker";
    public const string OrderWorker = "order-worker";
}

public static class MessageJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
}

public static class Money
{
    public static bool IsValid(decimal amount) =>
        amount > 0 && amount <= 999999999999.99m && decimal.Round(amount, 2) == amount;
}
