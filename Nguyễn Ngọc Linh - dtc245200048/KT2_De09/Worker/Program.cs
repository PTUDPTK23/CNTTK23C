using ExamRoomService.Worker;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddHostedService<ExamRoomWorker>();

using var host = builder.Build();
host.Run();
