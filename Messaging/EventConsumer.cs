using System.Text;
using System.Text.Json;
using Confluent.Kafka;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Messaging;

public partial class EventConsumer(Topics topics, IServiceScopeFactory scopes, ILogger<EventConsumer> log) : BackgroundService
{
    private static readonly UTF8Encoding Utf8 = new(false, true);

    partial void BeforeOffsetCommit(ConsumeResult<byte[], byte[]> record);

    protected override async Task ExecuteAsync(CancellationToken token)
    {
        using var failures = new ProducerBuilder<string, string>(new ProducerConfig
        {
            BootstrapServers = Environment.GetEnvironmentVariable("KAFKA"),
            EnableIdempotence = true,
            Acks = Acks.All,
            MessageTimeoutMs = 10000
        }).Build();

        while (!token.IsCancellationRequested)
        {
            try
            {
                using var consumer = new ConsumerBuilder<byte[], byte[]>(new ConsumerConfig
                {
                    BootstrapServers = Environment.GetEnvironmentVariable("KAFKA"),
                    GroupId = topics.Group,
                    AutoOffsetReset = AutoOffsetReset.Earliest,
                    EnableAutoCommit = false,
                    EnableAutoOffsetStore = false
                }).Build();
                consumer.Subscribe(topics.Incoming);
                try
                {
                    while (!token.IsCancellationRequested)
                    {
                        var record = consumer.Consume(token);
                        await Process(record, failures, token);
                        consumer.Commit(record);
                    }
                }
                finally { consumer.Close(); }
            }
            catch (Exception ex) when (!token.IsCancellationRequested)
            {
                log.LogWarning(ex, "Resuming from the last committed Kafka offset");
                await Task.Delay(1000, token);
            }
        }
    }

    private async Task Process(ConsumeResult<byte[], byte[]> record, IProducer<string, string> failures,
        CancellationToken token)
    {
        try
        {
            if (record.Message.Key is null || !Guid.TryParse(Utf8.GetString(record.Message.Key), out var messageId))
                throw new InvalidMessageException("Message key must be a UUID");
            if (record.Message.Value is null)
                throw new InvalidMessageException("Message payload is null");

            var payload = Utf8.GetString(record.Message.Value);
            await using var scope = scopes.CreateAsyncScope();
            var processor = scope.ServiceProvider.GetRequiredService<IEventProcessor>();
            await processor.Apply(messageId, payload, token);
        }
        catch (Exception ex) when (!token.IsCancellationRequested &&
            ex is JsonException or InvalidMessageException or DecoderFallbackException)
        {
            await Quarantine(record, ex, failures, token);
            return;
        }

        BeforeOffsetCommit(record);
    }

    private async Task Quarantine(ConsumeResult<byte[], byte[]> record, Exception error,
        IProducer<string, string> failures, CancellationToken token)
    {
        var failure = new FailedMessage(record.Topic, record.Partition.Value, record.Offset.Value,
            record.Message.Key is null ? null : Convert.ToBase64String(record.Message.Key),
            record.Message.Value is null ? null : Convert.ToBase64String(record.Message.Value),
            error.Message);
        var key = $"{record.Topic}:{record.Partition.Value}:{record.Offset.Value}";
        await failures.ProduceAsync(topics.DeadLetter, new Message<string, string>
        {
            Key = key,
            Value = JsonSerializer.Serialize(failure)
        }, token);
        log.LogWarning("Message {Message} moved to {Topic}: {Reason}", key, topics.DeadLetter, error.Message);
    }
}
