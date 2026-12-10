using EduSubmit.Grpc;
using Grpc.Net.Client;

var builder = WebApplication.CreateBuilder(args);

var gradingUrl = builder.Configuration["GradingUrl"] ?? "http://localhost:5101";

// Đăng ký 1 GrpcChannel dùng chung (Singleton) để tái sử dụng kết nối HTTP/2
builder.Services.AddSingleton(_ => GrpcChannel.ForAddress(gradingUrl));
// Đăng ký client stub gRPC qua DI để các endpoint tiêm trực tiếp
builder.Services.AddSingleton(provider =>
    new GradingService.GradingServiceClient(provider.GetRequiredService<GrpcChannel>()));

var app = builder.Build();

app.MapGet("/", () => $"Submission.GrpcApi dang chay. POST /api/submissions -> gRPC {gradingUrl}");

app.Run();
