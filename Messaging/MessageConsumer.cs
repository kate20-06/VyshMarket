using System.Text.Json;
using Contracts;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NATS.Client.JetStream;

namespace Messaging;

public abstract class MessageConsumer<T>(JetStreamBroker broker, ILogger logger,
    string stream, string subject, string durable) : BackgroundService where T : class
{
    protected abstract Task HandleAsync(T message, CancellationToken ct);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var consumer = await broker.GetConsumerAsync(stream, subject, durable, stoppingToken);
                await foreach (var delivery in consumer.ConsumeAsync<string>(
                    opts: new NatsJSConsumeOpts { MaxMsgs = 1 }, cancellationToken: stoppingToken))
                {
                    try
                    {
                        var message = JsonSerializer.Deserialize<T>(delivery.Data
                            ?? throw new InvalidDataException("Пустое сообщение."), MessageJson.Options)
                            ?? throw new InvalidDataException("Некорректное сообщение.");
                        await HandleAsync(message, stoppingToken);
                        await delivery.AckAsync(cancellationToken: stoppingToken);
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                    {
                        return;
                    }
                    catch (Exception ex)
                    {
                        logger.LogError(ex, "Ошибка обработки сообщения {Subject}; ACK не отправлен.", subject);
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Не удалось получить сообщения {Subject}.", subject);
            }
            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
        }
    }
}
