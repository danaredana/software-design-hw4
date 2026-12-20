namespace Messaging;

public interface IEventProcessor
{
    Task Apply(Guid messageId, string payload, CancellationToken token);
}

public class InvalidMessageException(string message) : Exception(message);

public record Topics(string Incoming, string Outgoing, string Group)
{
    public string DeadLetter => Incoming + ".dead-letter";
}

public record FailedMessage(
    string Topic, int Partition, long Offset,
    string? KeyBase64, string? PayloadBase64, string Error);
