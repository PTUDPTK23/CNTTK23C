using ExamRoom.Worker;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var builder = Host.CreateApplicationBuilder(args);

// Giảm log hệ thống để console dễ đọc.
builder.Logging.SetMinimumLevel(LogLevel.Warning);

// Yêu cầu 7: worker chạy độc lập, đăng ký consumer như hosted service.
builder.Services.AddHostedService<ExamRoomConsumer>();

using var host = builder.Build();
await host.RunAsync();
