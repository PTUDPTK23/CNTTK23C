using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Worker;

Console.OutputEncoding = Encoding.UTF8;

var builder = Host.CreateApplicationBuilder(args);

// Đăng ký BackgroundService xử lý phiếu từ hàng đợi RabbitMQ
builder.Services.AddHostedService<ExamRoomWorker>();

using var host = builder.Build();
host.Run();
