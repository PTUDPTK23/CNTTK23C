using Microsoft.AspNetCore.Server.Kestrel.Core;
using Server.Services;

var builder = WebApplication.CreateBuilder(args);

// Cấu hình Kestrel sử dụng HTTP/2 tại http://localhost:5000 cho gRPC
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(5000, listenOptions =>
    {
        listenOptions.Protocols = HttpProtocols.Http2;
    });
});

builder.Services.AddGrpc();

var app = builder.Build();

app.MapGrpcService<ExamRoomGrpcService>();
app.MapGet("/", () => "Server gRPC Chuẩn bị phòng thi đang chạy tại http://localhost:5000");

app.Run();
