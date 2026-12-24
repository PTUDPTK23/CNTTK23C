namespace Messaging.Contracts;

public static class QueueNames
{
    public const string TaskQueue = "demo.task.queue";
}

public record TaskMessage(
    Guid TaskId,
    string TaskName,
    int Priority,
    DateTimeOffset CreatedAt);
