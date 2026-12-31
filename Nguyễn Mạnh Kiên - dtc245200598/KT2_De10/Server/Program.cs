using System.Text;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Server.Services;

Console.OutputEncoding = Encoding.UTF8;

var builder = WebApplication.CreateBuilder(args);

// gRPC cần HTTP/2. Cổng cố định 5000 (khớp với mặc định của Client); endpoint không dùng TLS
// nên phải chỉ định rõ HttpProtocols.Http2 (Http1AndHttp2 trên HTTP thường sẽ chỉ nhận HTTP/1.1).
const int grpcPort = 5000;
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(grpcPort, listen => listen.Protocols = HttpProtocols.Http2);
});

builder.Services.AddGrpc();
builder.Services.AddSingleton<WaterPublisher>();

var app = builder.Build();

app.MapGrpcService<WaterGrpcService>();

app.Run();
