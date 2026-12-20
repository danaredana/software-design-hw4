using System.Text;
using System.Text.Json;
using Confluent.Kafka;
using Messaging;

public static class PoisonMessages
{
    public static async Task Run()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(100));
        var token = timeout.Token;
        using var producer = new ProducerBuilder<byte[], byte[]>(new ProducerConfig
        {
            BootstrapServers = "kafka:9092", Acks = Acks.All, EnableIdempotence = true
        }).Build();

        foreach (var topic in new[] { "payment-requested", "payment-completed" })
        {
            var key = Encoding.UTF8.GetBytes(Guid.NewGuid().ToString());
            var invalid = new[]
            {
                new Message<byte[], byte[]> { Key = Encoding.UTF8.GetBytes("invalid-key"), Value = Encoding.UTF8.GetBytes("{}") },
                new Message<byte[], byte[]> { Key = key, Value = Encoding.UTF8.GetBytes("{") },
                new Message<byte[], byte[]> { Key = key, Value = Encoding.UTF8.GetBytes("{}") },
                new Message<byte[], byte[]> { Key = key, Value = Encoding.UTF8.GetBytes("null") },
                new Message<byte[], byte[]> { Key = key, Value = null! },
                new Message<byte[], byte[]> { Key = key, Value = new byte[] { 0xff } },
                new Message<byte[], byte[]> { Key = new byte[] { 0xff }, Value = Encoding.UTF8.GetBytes("{}") },
                new Message<byte[], byte[]> { Key = null!, Value = Encoding.UTF8.GetBytes("{}") },
                new Message<byte[], byte[]> { Key = key, Value = Encoding.UTF8.GetBytes(topic == "payment-requested"
                    ? JsonSerializer.Serialize(new { OrderId = Guid.NewGuid(), UserId = Guid.NewGuid(), Amount = -1 })
                    : JsonSerializer.Serialize(new { OrderId = Guid.Empty, Paid = true })) }
            };
            var expected = new Dictionary<long, Message<byte[], byte[]>>();
            foreach (var message in invalid)
            {
                var sent = await producer.ProduceAsync(topic, message, token);
                expected.Add(sent.Offset.Value, message);
            }

            using var consumer = new ConsumerBuilder<string, string>(new ConsumerConfig
            {
                BootstrapServers = "kafka:9092", GroupId = Guid.NewGuid().ToString(),
                AutoOffsetReset = AutoOffsetReset.Earliest, EnableAutoCommit = false
            }).Build();
            consumer.Subscribe(topic + ".dead-letter");
            while (expected.Count > 0)
            {
                var received = consumer.Consume(token);
                var failure = JsonSerializer.Deserialize<FailedMessage>(received.Message.Value)
                    ?? throw new Exception("Missing dead-letter envelope");
                if (!expected.TryGetValue(failure.Offset, out var original)) continue;

                var originalKey = original.Key is null ? null : Convert.ToBase64String(original.Key);
                var originalPayload = original.Value is null ? null : Convert.ToBase64String(original.Value);
                if (failure.Topic != topic || failure.Partition != 0
                    || failure.KeyBase64 != originalKey || failure.PayloadBase64 != originalPayload
                    || string.IsNullOrWhiteSpace(failure.Error)
                    || received.Message.Key != $"{topic}:0:{failure.Offset}")
                    throw new Exception("Dead-letter envelope does not preserve the source record");

                expected.Remove(failure.Offset);
            }
            consumer.Close();
            Console.WriteLine($"PASS dead-letter: {topic}, 9 invalid records preserved with errors.");
        }
    }
}
