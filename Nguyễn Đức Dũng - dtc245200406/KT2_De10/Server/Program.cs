using System.Net;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Server;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.Listen(IPAddress.Loopback, 5001, listen => listen.Protocols = HttpProtocols.Http2);
});

builder.Services.AddGrpc();
builder.Services.AddSingleton<WaterPublisher>();

var app = builder.Build();

app.MapGrpcService<WaterService>();
app.MapGet("/", () => "Water gRPC service");

app.Run();
