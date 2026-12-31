using CalcGrpcService.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddGrpc();

var app = builder.Build();

app.MapGrpcService<CalculatorService>();
app.MapGet("/", () => "CalcGrpcService dang chay gRPC tren HTTP/2 (http://localhost:5200).");

app.Run();
