using GradingService.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddGrpc();

var app = builder.Build();

app.MapGrpcService<GradingServiceImpl>();
app.MapGet("/", () => "GradingService dang chay.");

app.Run();
