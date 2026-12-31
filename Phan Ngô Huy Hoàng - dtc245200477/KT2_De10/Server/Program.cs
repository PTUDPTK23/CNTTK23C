using System.Text;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Server.Services;

Console.OutputEncoding = Encoding.UTF8;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(5000, o => o.Protocols = HttpProtocols.Http2);
});


// Câu 2: Đăng ký dịch vụ gRPC (và RabbitMQ publisher cho Câu 6)
builder.Services.AddGrpc();
builder.Services.AddSingleton<RabbitMqPublisher>();

var app = builder.Build();


// Câu 2: Ánh xạ dịch vụ gRPC
app.MapGrpcService<WaterDeliveryService>();
app.MapGet("/", () => "gRPC WaterDelivery Server is running.");

app.Run();
