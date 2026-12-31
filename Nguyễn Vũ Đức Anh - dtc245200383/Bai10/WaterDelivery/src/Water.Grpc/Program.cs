using Water.Grpc.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddGrpc();

var app = builder.Build();
app.MapGet("/", () => Results.Ok(new { service = "Water.Grpc", status = "running" }));
app.MapGrpcService<WaterDeliveryService>();
app.Run();
