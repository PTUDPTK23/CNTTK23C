using Grading.GrpcService.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddGrpc();
builder.Services.AddSingleton<SubmissionHistoryStore>();
builder.Services.AddSingleton<NotificationStore>();

var app = builder.Build();

app.MapGrpcService<Grading.GrpcService.Services.GradingService>();
app.MapGrpcService<Grading.GrpcService.Services.NotificationService>();

app.MapGet("/", () => "Grading.GrpcService dang chay.");

app.Run();
