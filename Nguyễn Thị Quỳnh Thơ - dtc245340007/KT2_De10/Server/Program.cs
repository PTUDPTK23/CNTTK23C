using Microsoft.AspNetCore.Server.Kestrel.Core;
using Server.Services;

var builder = WebApplication.CreateBuilder(args);

// Cấu hình Kestrel hỗ trợ HTTP/2 cho gRPC không cần TLS trên localhost
builder.WebHost.ConfigureKestrel(options =>
{
    options.ConfigureEndpointDefaults(listenOptions =>
    {
        listenOptions.Protocols = HttpProtocols.Http2;
    });
});

// Đăng ký dịch vụ RabbitMQ và gRPC
builder.Services.AddSingleton(new RabbitMqPublisher("localhost"));
builder.Services.AddGrpc();

var app = builder.Build();

// Ánh xạ dịch vụ gRPC
app.MapGrpcService<WaterService>();
app.MapGet("/", () => "WaterOrder gRPC service is running. Use a gRPC client to call RequestWater.");

app.Run();
