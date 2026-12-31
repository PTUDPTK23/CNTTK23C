using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Worker;

// Đặt UTF-8 để dòng phiếu in ra (kể cả địa điểm có dấu tiếng Việt) luôn đúng khi bị chuyển hướng ra file.
Console.OutputEncoding = Encoding.UTF8;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddHostedService<WaterConsumerService>();

var host = builder.Build();
await host.RunAsync();
