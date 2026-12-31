using EventDrivenNotificationSystem.Contracts;
using Grading.Worker;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddHostedService<GradingWorker>();
var host = builder.Build();
await host.RunAsync();
