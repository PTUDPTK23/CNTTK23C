using ExamRoomService.Services;
using Microsoft.AspNetCore.Server.Kestrel.Core;

var builder = WebApplication.CreateBuilder(args);

// Mac dinh chay http://localhost:5200 (co the ghi de bang --urls hoac ASPNETCORE_URLS).
if (string.IsNullOrWhiteSpace(builder.Configuration["urls"]))
{
    builder.WebHost.UseUrls("http://localhost:5200");
}

// gRPC tren http:// khong TLS can HTTP/2 ro rang (h2c), ke ca khi chay DLL tu thu muc khac.
builder.WebHost.ConfigureKestrel(options =>
{
    options.ConfigureEndpointDefaults(listenOptions =>
    {
        listenOptions.Protocols = HttpProtocols.Http2;
    });
});

builder.Services.AddGrpc();
builder.Services.AddSingleton<ExamRoomTicketPublisher>();

var app = builder.Build();

app.MapGrpcService<ExamRoomPreparerService>();
app.MapGet("/", () => "ExamRoomService gRPC dang chay.");

app.Run();
