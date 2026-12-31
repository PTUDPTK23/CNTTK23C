using System.Text;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Server.Services;

Console.OutputEncoding = Encoding.UTF8;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});

builder.WebHost.ConfigureKestrel(options =>
{
    options.ConfigureEndpointDefaults(listenOptions =>
    {
        listenOptions.Protocols = HttpProtocols.Http2;
    });
});

var hasUrlsArg = args.Any(a => a.StartsWith("--urls", StringComparison.OrdinalIgnoreCase));
var hasAspNetCoreUrls = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS"));
if (!hasUrlsArg && !hasAspNetCoreUrls && string.IsNullOrWhiteSpace(builder.Configuration["Urls"]))
{
    builder.WebHost.UseUrls("http://localhost:5101");
}

builder.Services.AddGrpc();
builder.Services.AddSingleton<RabbitMqWaterPublisher>();

var app = builder.Build();

app.MapGrpcService<WaterDeliveryGrpcService>();
app.MapGet("/", () => "WaterDelivery gRPC Server dang hoat dong.");

app.Run();
