using Messaging.Contracts;
using RabbitMQ.Client;
using TaskProcessor;

// Worker Service: Host quản lý vòng đời, không mở cổng HTTP (Mã nguồn 6.8, 6.9).
var builder = Host.CreateApplicationBuilder(args);

// Connection là tài nguyên đắt (bắt tay TCP + xác thực) -> tạo MỘT lần, dùng suốt ứng dụng.
builder.Services.AddSingleton<IConnection>(_ =>
{
    var factory = new ConnectionFactory
    {
        HostName = builder.Configuration["RabbitMQ:HostName"] ?? "localhost",
        AutomaticRecoveryEnabled = true,                         // 6.9: tự kết nối lại khi broker khôi phục
        NetworkRecoveryInterval = TimeSpan.FromSeconds(10)
    };

    return factory.CreateConnectionAsync("TaskProcessor").GetAwaiter().GetResult();
});

// Lớp nền kế thừa BackgroundService, Host gọi StartAsync/StopAsync và truyền stoppingToken.
builder.Services.AddHostedService<QueueWorker>();

builder.Build().Run();
