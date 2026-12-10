using CalcGrpc.Server.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddGrpc();

var app = builder.Build();
app.MapGet("/", () => Results.Ok(new { service = "CalcGrpc.Server", status = "running" }));
app.MapGrpcService<CalculatorService>();
app.Run();
