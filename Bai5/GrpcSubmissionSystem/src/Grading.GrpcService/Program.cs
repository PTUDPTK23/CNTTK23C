using Grading.GrpcService.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddGrpc();
builder.Services.AddSingleton<GradeStore>();
builder.Services.AddSingleton<NotificationStore>();

var app = builder.Build();

app.MapGrpcService<GradingService>();
app.MapGrpcService<NotificationService>();

app.MapGet("/", () => Results.Text(
    "Grading.GrpcService dang chay (HTTP/2 + Protobuf, cong 5101). " +
    "Day la API noi bo: trinh duyet khong goi truc tiep duoc, hay dung Submission.GrpcApi hoac Submission.GrpcClient."));

app.Run();
