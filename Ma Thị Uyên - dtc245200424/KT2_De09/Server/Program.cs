using System.Text;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Server.Messaging;
using Server.Services;

Console.OutputEncoding = Encoding.UTF8;

var builder = WebApplication.CreateBuilder(args);

var port = int.TryParse(builder.Configuration["Port"], out var configuredPort) ? configuredPort : 5000;
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(port, listenOptions =>
    {
        // gRPC dùng HTTP/2 không TLS trên localhost.
        listenOptions.Protocols = HttpProtocols.Http2;
    });
});

builder.Services.AddGrpc();
builder.Services.AddSingleton<RabbitMqPublisher>();

var app = builder.Build();

app.MapGrpcService<WaterDeliveryService>();

app.Run();
