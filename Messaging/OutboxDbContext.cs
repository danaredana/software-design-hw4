using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Messaging;

public record OutboxMessage(Guid Id, string Payload)
{
    public long Sequence { get; init; }
}

public abstract class OutboxDbContext(DbContextOptions options) : DbContext(options)
{
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();

    public void Enqueue<T>(T body) =>
        Outbox.Add(new OutboxMessage(Guid.NewGuid(), JsonSerializer.Serialize(body)));

    protected override void OnModelCreating(ModelBuilder model)
    {
        var message = model.Entity<OutboxMessage>();
        message.ToTable("outbox");
        message.HasKey(x => x.Sequence).HasName("outbox_pkey");
        message.Property(x => x.Sequence).HasColumnName("sequence").UseIdentityAlwaysColumn();
        message.Property(x => x.Id).HasColumnName("id");
        message.HasAlternateKey(x => x.Id).HasName("outbox_id_key");
        message.Property(x => x.Payload).HasColumnName("payload");
    }
}
