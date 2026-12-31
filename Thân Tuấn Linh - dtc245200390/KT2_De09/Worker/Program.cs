using System.Text;
using ExamRoomWorker;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

Console.OutputEncoding = Encoding.UTF8;

var builder = Host.CreateApplicationBuilder(args);

// Worker chạy độc lập, không phụ thuộc dịch vụ gRPC.
builder.Services.AddHostedService<ExamRoomQueueWorker>();

using var host = builder.Build();
host.Run();
