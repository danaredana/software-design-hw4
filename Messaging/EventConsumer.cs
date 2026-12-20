using Microsoft.Extensions.DependencyInjection;
using Confluent.Kafka;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Messaging;

public partial class EventConsumer(Topics topics, IServiceScopeFactory scopes, ILogger<EventConsumer> log) : BackgroundService
{
    partial void BeforeOffsetCommit(ConsumeResult<string, string> record);
    
    protected override async Task ExecuteAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                using var consumer = new ConsumerBuilder<string,string>(new ConsumerConfig {
                    BootstrapServers = Environment.GetEnvironmentVariable("KAFKA"),
                    GroupId = topics.Group, AutoOffsetReset = AutoOffsetReset.Earliest,
                    EnableAutoCommit = false, EnableAutoOffsetStore = false
                }).Build();
                consumer.Subscribe(topics.Incoming);
                try
                {
                    while (!token.IsCancellationRequested)
                    {
                        var record = consumer.Consume(token);
                        await using var scope = scopes.CreateAsyncScope();
                        var processor = scope.ServiceProvider.GetRequiredService<IEventProcessor>();
                        await processor.Apply(Guid.Parse(record.Message.Key), record.Message.Value, token);
                        BeforeOffsetCommit(record);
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
}

