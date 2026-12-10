using CalcGrpcService.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddGrpc();

var app = builder.Build();
app.MapGrpcService<CalculatorService>();
app.MapGet("/", () => "CalcGrpcService dang chay (HTTP/2 gRPC).");
app.Run();
