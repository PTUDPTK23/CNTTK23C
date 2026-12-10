using Grading.GrpcService.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddGrpc();
builder.Services.AddSingleton<GradingHistoryStore>();

var app = builder.Build();

app.MapGrpcService<GradingService>();
app.MapGet("/", () => "Grading.GrpcService is running.");

app.Run();