using CalcGrpcService.Services;

var builder = WebApplication.CreateBuilder(args);

// Đăng ký dịch vụ lõi gRPC (HTTP/2 + Protobuf)
builder.Services.AddGrpc();

var app = builder.Build();

// Ánh xạ service gRPC theo package + service (/calc.Calculator/*)
app.MapGrpcService<CalculatorService>();
app.MapGet("/", () => "CalcGrpcService dang chay.");

app.Run();
