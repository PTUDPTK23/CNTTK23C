using Grading.GrpcService.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<GradingStore>();
builder.Services.AddGrpc();

var app = builder.Build();
app.MapGrpcService<GradingService>();
app.Run();