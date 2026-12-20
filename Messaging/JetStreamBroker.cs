using Contracts;
using NATS.Client.JetStream;
using NATS.Client.JetStream.Models;
using NATS.Net;

namespace Messaging;

public sealed class JetStreamBroker : IAsyncDisposable
{
    private readonly NatsClient _client;
    private readonly INatsJSContext _context;

    public JetStreamBroker(string url)
    {
        _client = new NatsClient(url);
        _context = _client.CreateJetStreamContext();
    }

    public async Task EnsureStreamAsync(string stream, string subject, CancellationToken ct)
    {
        await _context.CreateOrUpdateStreamAsync(new StreamConfig(stream, new[] { subject })
        {
            Storage = StreamConfigStorage.File,
            Retention = StreamConfigRetention.Workqueue,
            Discard = StreamConfigDiscard.New,
            DuplicateWindow = TimeSpan.FromMinutes(2)
        }, ct);
    }

    public async Task PublishAsync(OutboxMessage message, CancellationToken ct)
    {
        var stream = message.Subject switch
        {
            Subjects.PaymentRequested => Subjects.RequestsStream,
            Subjects.PaymentCompleted => Subjects.ResultsStream,
            _ => throw new InvalidOperationException("Неизвестный subject.")
        };
        await EnsureStreamAsync(stream, message.Subject, ct);
        var ack = await _context.PublishAsync(message.Subject, message.Payload,
            opts: new NatsJSPubOpts { MsgId = message.Id.ToString() }, cancellationToken: ct);
        ack.EnsureSuccess();
    }

    public async Task<INatsJSConsumer> GetConsumerAsync(string stream, string subject,
        string durable, CancellationToken ct)
    {
        await EnsureStreamAsync(stream, subject, ct);
        return await _context.CreateOrUpdateConsumerAsync(stream, new ConsumerConfig
        {
            Name = durable,
            DurableName = durable,
            FilterSubject = subject,
            AckPolicy = ConsumerConfigAckPolicy.Explicit,
            AckWait = TimeSpan.FromSeconds(30),
            MaxDeliver = -1
        }, ct);
    }

    public ValueTask DisposeAsync() => _client.DisposeAsync();
}
