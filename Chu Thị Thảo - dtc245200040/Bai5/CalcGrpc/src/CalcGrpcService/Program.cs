
using CalcGrpcService.Services;
using Microsoft.AspNetCore.Server.Kestrel.Core;

var builder = WebApplication.CreateBuilder(args);

// Cau hinh Kestrel su dung HTTP/2 tren cong 5200.
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(5200, listenOptions =>
    {
        listenOptions.Protocols = HttpProtocols.Http2;
    });
});

// Dang ky dich vu gRPC.
builder.Services.AddGrpc();

var app = builder.Build();

// Dang ky CalculatorService.
app.MapGrpcService<CalculatorService>();

// Trang kiem tra server.
app.MapGet("/", () => "Calculator gRPC Server is running.");

app.Run();
