using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Worker;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddHostedService<WaterOrderWorker>();

using var host = builder.Build();
host.Run();
