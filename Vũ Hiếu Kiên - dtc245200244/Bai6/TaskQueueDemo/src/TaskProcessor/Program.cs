using RabbitMQ.Client;
using TaskProcessor;

var builder = Host.CreateApplicationBuilder(args);

// Connection: tạo MỘT lần, singleton, dùng suốt vòng đời ứng dụng.
builder.Services.AddSingleton<IConnection>(_ =>
{
    var factory = new ConnectionFactory
    {
        HostName = builder.Configuration["RabbitMQ:HostName"] ?? "localhost",
        AutomaticRecoveryEnabled = true,
        NetworkRecoveryInterval = TimeSpan.FromSeconds(10)
    };
    return factory.CreateConnectionAsync("TaskProcessor").GetAwaiter().GetResult();
});

builder.Services.AddHostedService<QueueWorker>();

builder.Build().Run();
