using Microsoft.AspNetCore.Server.Kestrel.Core;
using RabbitMQ.Client;
using Server.Services;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(5000, listenOptions =>
    {
        listenOptions.Protocols = HttpProtocols.Http2;
    });
});

builder.Services.AddGrpc();
builder.Services.AddSingleton<IConnectionFactory>(_ => new ConnectionFactory
{
    HostName = "localhost"
});

var app = builder.Build();

app.MapGrpcService<ExamRoomGrpcService>();
app.MapGet("/", () => "gRPC ExamRoomService đang chạy trên http://localhost:5000");

app.Run();
