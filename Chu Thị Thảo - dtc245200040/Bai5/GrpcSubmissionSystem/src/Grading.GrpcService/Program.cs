
using Grading.GrpcService.Services;
using Microsoft.AspNetCore.Server.Kestrel.Core;

var builder = WebApplication.CreateBuilder(args);

// Cau hinh Kestrel su dung HTTP/2 tren cong 5101.
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(5101, listenOptions =>
    {
        listenOptions.Protocols = HttpProtocols.Http2;
    });
});

// Dang ky dich vu gRPC.
builder.Services.AddGrpc();

var app = builder.Build();

// Dang ky GradingService.
app.MapGrpcService<GradingServiceImpl>();

app.MapGet("/", () =>
    "Grading gRPC Server is running on port 5101.");

app.Run();
