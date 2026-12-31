using Microsoft.AspNetCore.Server.Kestrel.Core;
using RabbitMQ.Client;
using Server.Services;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(5000, listen => listen.Protocols = HttpProtocols.Http2);
});

var factory = new ConnectionFactory { HostName = "localhost" };
var connection = await factory.CreateConnectionAsync();

builder.Services.AddSingleton<IConnection>(connection);
builder.Services.AddGrpc();

var app = builder.Build();
app.MapGrpcService<WaterServiceImpl>();
app.MapGet("/", () => "Water gRPC Server OK");
await app.RunAsync();