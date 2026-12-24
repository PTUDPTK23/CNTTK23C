using RabbitMQ.Client;
using TaskProcessor;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddSingleton<IConnection>(_ =>
{
    var hostName = Environment.GetEnvironmentVariable("RabbitMQ_HostName")
        ?? builder.Configuration["RabbitMQ:HostName"]
        ?? "localhost";

    var factory = new ConnectionFactory
    {
        HostName = hostName,
        AutomaticRecoveryEnabled = true,
        NetworkRecoveryInterval = TimeSpan.FromSeconds(10)
    };

    return factory.CreateConnectionAsync().GetAwaiter().GetResult();
});

builder.Services.AddHostedService<QueueWorker>();

builder.Build().Run();
