using ExamRoomServer.Messaging;
using ExamRoomServer.Services;
using Microsoft.AspNetCore.Server.Kestrel.Core;

var builder = WebApplication.CreateBuilder(args);

// gRPC cần HTTP/2; cấu hình Kestrel lắng nghe HTTP/2 không TLS (h2c) trên cổng 5000.
var port = int.TryParse(Environment.GetEnvironmentVariable("EXAM_GRPC_PORT"), out var configuredPort)
    ? configuredPort
    : 5000;

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(port, listenOptions =>
    {
        listenOptions.Protocols = HttpProtocols.Http2;
    });
});

// Đăng ký dịch vụ gRPC và bộ gửi phiếu RabbitMQ.
builder.Services.AddGrpc();
builder.Services.AddSingleton<ExamRoomPublisher>();

var app = builder.Build();

// Ánh xạ lớp dịch vụ kế thừa ExamRoom.ExamRoomBase vào pipeline gRPC.
app.MapGrpcService<ExamRoomService>();

app.Run();
