using Microsoft.AspNetCore.Server.Kestrel.Core;
using RabbitMQ.Client;
using Server.Services;

var builder = WebApplication.CreateBuilder(args);

// Cấu hình Kestrel chạy HTTP/2 trên cổng 5000 (không TLS)
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(5000, o => o.Protocols = HttpProtocols.Http2);
});

// YC 2: Đăng ký gRPC
builder.Services.AddGrpc();

// Kết nối RabbitMQ (đổi "localhost" thành "192.168.119.128" nếu dùng máy ảo Ubuntu)
var factory = new ConnectionFactory
{
    HostName = "192.168.119.128"
};
var rabbitConnection = await factory.CreateConnectionAsync();
builder.Services.AddSingleton(rabbitConnection);

var app = builder.Build();

// YC 2: Ánh xạ dịch vụ gRPC
app.MapGrpcService<WaterDeliveryServiceImpl>();

app.Run();