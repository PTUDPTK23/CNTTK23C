using RabbitMQ.Client;

namespace EduSubmit.Contracts;

/// <summary>
/// Tạo kết nối tới broker với tên mang MSSV để tab Connections trên trang quản trị
/// thấy rõ: Submission.Api-&lt;MSSV&gt;, Grading.Worker-&lt;MSSV&gt;, Notification.Api-&lt;MSSV&gt;.
/// </summary>
public static class RabbitMqConnection
{
    public static Task<IConnection> ConnectAsync(string serviceName, CancellationToken cancellationToken = default)
    {
        var factory = new ConnectionFactory
        {
            HostName = "localhost",
            Port = 5672,
            UserName = "guest",
            Password = "guest",
            ClientProvidedName = $"{serviceName}-{StudentInfo.Mssv}",
        };
        return factory.CreateConnectionAsync(cancellationToken);
    }

    public static string Stamp() =>
        $"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}]";
}
