using RabbitMQ.Client;
using TaskProcessor;

var builder = Host.CreateApplicationBuilder(args);

// Connection: tao MOT lan (singleton), dung suot ung dung, tu phuc hoi khi mat ket noi
builder.Services.AddSingleton<IConnection>(_ =>
{
    var factory = new ConnectionFactory
    {
        HostName = builder.Configuration["RabbitMQ:HostName"] ?? "localhost",
        AutomaticRecoveryEnabled = true,
        NetworkRecoveryInterval = TimeSpan.FromSeconds(10)
    };
    return factory.CreateConnectionAsync().GetAwaiter().GetResult();
});

// Dang ky lop chay nen; Host se quan ly vong doi cua no
builder.Services.AddHostedService<QueueWorker>();

builder.Build().Run();