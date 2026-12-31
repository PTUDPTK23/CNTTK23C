using Microsoft.AspNetCore.Server.Kestrel.Core;
using Server.Services;

var builder = WebApplication.CreateBuilder(args);

// gRPC không dùng TLS cần cổng chạy HTTP/2
builder.WebHost.ConfigureKestrel(options =>
    options.ListenLocalhost(5000, listen => listen.Protocols = HttpProtocols.Http2));

builder.Services.AddGrpc();

var app = builder.Build();
app.MapGrpcService<ExamRoomService>();
app.Run();
