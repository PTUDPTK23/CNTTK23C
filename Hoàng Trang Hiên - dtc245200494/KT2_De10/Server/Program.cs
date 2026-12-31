using Microsoft.AspNetCore.Server.Kestrel.Core;
using Server.Messaging;
using Server.Services;

var builder = WebApplication.CreateBuilder(args);

var port = int.TryParse(Environment.GetEnvironmentVariable("GRPC_PORT"), out var envPort)
    ? envPort
    : 5150;

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(port, listenOptions =>
    {
        listenOptions.Protocols = HttpProtocols.Http2;
    });
});

builder.Services.AddGrpc();
builder.Services.AddSingleton<RabbitMqPublisher>();

var app = builder.Build();

app.MapGrpcService<WaterDeliveryService>();

app.Run();
