using EduSubmit.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

var builder = WebApplication.CreateBuilder(args);

var gradingUrl = builder.Configuration["GradingUrl"] ?? "http://localhost:5101";

// Một kênh dùng chung cho cả ứng dụng
builder.Services.AddSingleton(_ => GrpcChannel.ForAddress(gradingUrl));
// Client sinh từ .proto, đăng ký vào DI
builder.Services.AddSingleton(provider =>
    new GradingService.GradingServiceClient(provider.GetRequiredService<GrpcChannel>()));

var app = builder.Build();

app.MapGet("/", () => "Submission.GrpcApi dang chay. POST /api/submissions -> gRPC http://localhost:5101");

app.Run();