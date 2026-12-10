using CalcGrpcService.Services;

var builder = WebApplication.CreateBuilder(args);

// Dang ky phan loi gRPC: HTTP/2, dong goi Protobuf, middleware.
builder.Services.AddGrpc();

var app = builder.Build();

// Gan lop dich vu vao tuyen /calc.Calculator/* (tuyen sinh tu package + service).
app.MapGrpcService<CalculatorService>();

// Endpoint de nguoi doc biet dich vu dang chay; may khach gRPC khong dung endpoint nay.
app.MapGet("/", () => "CalcGrpcService dang chay (HTTP/2 only). Dung CalcGrpcClient de goi gRPC.");

app.Run();
