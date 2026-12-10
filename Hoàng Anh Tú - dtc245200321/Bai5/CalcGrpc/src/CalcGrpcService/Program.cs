using CalcGrpcService.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddGrpc();

var app = builder.Build();
app.MapGrpcService<CalculatorService>();
app.MapGet("/", () => "CalcGrpcService dang chay. Dung CalcGrpcClient de goi gRPC.");
app.Run();
