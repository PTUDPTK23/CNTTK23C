using System.Text;
using Grpc.AspNetCore.Server;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using RabbitMQ.Client;

Console.OutputEncoding = new UTF8Encoding(false);

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options =>
    options.ListenLocalhost(5000, listenOptions => listenOptions.Protocols = HttpProtocols.Http2));
builder.Services.AddGrpc();

var factory = new ConnectionFactory { HostName = "localhost" };
await using var connection = await factory.CreateConnectionAsync();
builder.Services.AddSingleton<IConnection>(connection);

var app = builder.Build();
app.MapGrpcService<WaterServiceImpl>();
app.Run();
