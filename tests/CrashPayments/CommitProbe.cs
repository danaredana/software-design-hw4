using Contracts;
using System.Text;
using System.Text.Json;
using Confluent.Kafka;

namespace Messaging;

public partial class EventConsumer
{
    partial void BeforeOffsetCommit(ConsumeResult<byte[], byte[]> record)
    {
        var request = JsonSerializer.Deserialize<PaymentRequested>(record.Message.Value);
        if (request?.UserId.ToString() != Environment.GetEnvironmentVariable("CRASH_TEST_USER"))
            return;

        const string marker = "/tmp/payment-before-offset";
        var identity = $"{record.TopicPartitionOffset} {Encoding.UTF8.GetString(record.Message.Key)}";
        if (File.Exists(marker))
        {
            Console.WriteLine($"REDELIVERY {identity}");
            return;
        }

        File.WriteAllText(marker, identity);
        Console.WriteLine($"BEFORE_COMMIT {identity}");
        Thread.Sleep(Timeout.Infinite);
    }
}
