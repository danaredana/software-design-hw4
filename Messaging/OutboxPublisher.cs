using Confluent.Kafka;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Messaging;

public class OutboxPublisher(IServiceScopeFactory scopes, Topics topics, ILogger<OutboxPublisher> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken token)
    {
        using var producer = new ProducerBuilder<string,string>(new ProducerConfig {
            BootstrapServers = Environment.GetEnvironmentVariable("KAFKA"),
            EnableIdempotence = true, Acks = Acks.All, MessageTimeoutMs = 10000
        }).Build();

        while (!token.IsCancellationRequested)
        {
            try
            {
                if (await PublishOne(producer, token)) continue;
            }
            catch (Exception ex) when (!token.IsCancellationRequested)
            {
                log.LogWarning(ex, "Outbox publication will be retried");
            }
            await Task.Delay(300, token);
        }
    }

    private async Task<bool> PublishOne(IProducer<string,string> producer, CancellationToken token)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OutboxDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var batch = await db.Outbox.FromSqlRaw(
            "SELECT * FROM outbox ORDER BY sequence LIMIT 1 FOR UPDATE SKIP LOCKED").ToListAsync(token);
        if (batch.Count == 0) return false;

        var entry = batch[0];
        await producer.ProduceAsync(topics.Outgoing,
            new Message<string,string> { Key = entry.Id.ToString(), Value = entry.Payload }, token);
        db.Outbox.Remove(entry);
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return true;
    }
}
