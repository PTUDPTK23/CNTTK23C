using Microsoft.AspNetCore.Server.Kestrel.Core;
using Server;

var builder = WebApplication.CreateBuilder(args);

// Bắt buộc Kestrel sử dụng HTTP/2 cho cổng HTTP 5000 (gRPC cleartext)
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(5000, o => o.Protocols = HttpProtocols.Http2);
});

builder.Services.AddGrpc();

var app = builder.Build();

app.MapGrpcService<WaterServiceImpl>();
app.MapGet("/", () => "Water Delivery gRPC Server đang chạy.");

app.Run();