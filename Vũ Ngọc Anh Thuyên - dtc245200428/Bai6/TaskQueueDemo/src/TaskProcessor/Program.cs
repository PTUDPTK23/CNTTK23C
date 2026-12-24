using RabbitMQ.Client;
using TaskProcessor;

var windowTitle = Environment.GetEnvironmentVariable("WORKER_WINDOW_TITLE");
if (!string.IsNullOrWhiteSpace(windowTitle))
{
    try { Console.Title = windowTitle; } catch { }
}

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddSingleton<IConnection>(sp =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var hostName = config["RabbitMQ:HostName"]
        ?? config["RabbitMq:HostName"]
        ?? "localhost";
    var workerName = config["Worker:Name"] ?? "W1";

    var factory = new ConnectionFactory
    {
        HostName = hostName,
        AutomaticRecoveryEnabled = true,
        NetworkRecoveryInterval = TimeSpan.FromSeconds(10),
        TopologyRecoveryEnabled = true
    };

    return factory
        .CreateConnectionAsync($"TaskProcessor-{workerName}")
        .GetAwaiter()
        .GetResult();
});

builder.Services.AddHostedService<QueueWorker>();

var host = builder.Build();
host.Run();
