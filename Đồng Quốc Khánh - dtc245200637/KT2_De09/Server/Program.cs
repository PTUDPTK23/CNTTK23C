using System.Net;
using ExamRoom.Server;
using ExamRoom.Server.Services;
using Microsoft.AspNetCore.Server.Kestrel.Core;

var builder = WebApplication.CreateBuilder(args);

// Yêu cầu 2: đăng ký dịch vụ gRPC.
builder.Services.AddGrpc();
builder.Services.AddSingleton<RabbitPublisher>();

// Lắng nghe HTTP/2 không mã hóa trên cổng 5001 (khớp với Client).
builder.WebHost.ConfigureKestrel(options =>
{
    options.Listen(IPAddress.Loopback, 5001, listen => listen.Protocols = HttpProtocols.Http2);
});

var app = builder.Build();

// Yêu cầu 2: ánh xạ dịch vụ gRPC.
app.MapGrpcService<ExamRoomGrpcService>();
app.MapGet("/", () => "ExamRoom gRPC server đang chạy trên cổng 5001.");

app.Run();
