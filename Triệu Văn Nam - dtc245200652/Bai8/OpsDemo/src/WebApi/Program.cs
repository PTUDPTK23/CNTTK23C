var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapGet("/", () => $"WebApi (Bai 8) {StudentInfo.Tag} dang chay.");

app.Run();
