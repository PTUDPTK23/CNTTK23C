using Microsoft.AspNetCore.Server.Kestrel.Core;
using RabbitMQ.Client;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(5000, listenOptions =>
    {
        listenOptions.Protocols = HttpProtocols.Http2;
    });
});

var factory = new ConnectionFactory { HostName = "localhost" };
var rabbitConnection = await factory.CreateConnectionAsync();
builder.Services.AddSingleton(rabbitConnection);

builder.Services.AddGrpc();

var app = builder.Build();
app.MapGrpcService<ExamRoomGrpcService>();
app.MapGet("/", () => "ExamRoom gRPC Server đang chạy.");
app.Run();