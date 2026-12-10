using EduSubmit.Grpc;
using Microsoft.AspNetCore.Server.Kestrel.Core;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(5102, listenOptions =>
    {
        listenOptions.Protocols = HttpProtocols.Http1AndHttp2;
    });
});

builder.Services.AddControllers();

builder.Services.AddGrpcClient<GradingService.GradingServiceClient>(options =>
{
    options.Address = new Uri("http://localhost:5101");
});

var app = builder.Build();

app.MapControllers();
app.MapGet("/", () => "Submission.GrpcApi is running on http://localhost:5102");

app.Run();