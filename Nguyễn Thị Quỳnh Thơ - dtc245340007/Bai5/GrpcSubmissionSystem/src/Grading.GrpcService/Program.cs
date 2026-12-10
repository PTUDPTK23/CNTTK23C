using Grading.GrpcService.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<GradingStore>();
builder.Services.AddGrpc();

var app = builder.Build();

app.MapGrpcService<GradingService>();
app.MapGet("/", () => "Grading.GrpcService dang chay gRPC tren HTTP/2 (http://localhost:5101).");

app.Run();
