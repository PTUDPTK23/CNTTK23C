namespace Messaging.Contracts;

/// <summary>
/// Tên hàng đợi dùng chung cho cả bên gửi (MessageSender) và bên nhận (TaskProcessor).
/// Viết sai tên hàng đợi không gây lỗi biên dịch nếu gõ chuỗi trực tiếp,
/// nên hằng số này là một phần của hợp đồng thông điệp (Mã nguồn 6.3).
/// </summary>
public static class QueueNames
{
    public const string TaskQueue = "demo.task.queue";
}

/// <summary>
/// Thông điệp gửi qua RabbitMQ. Trên dây là JSON (UTF-8 byte), không phải nhị phân .NET.
/// </summary>
public sealed record TaskMessage(
    string TaskId,
    string TaskName,
    int Priority,
    DateTimeOffset CreatedAt);
