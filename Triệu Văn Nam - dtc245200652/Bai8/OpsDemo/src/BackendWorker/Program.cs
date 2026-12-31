var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapGet("/", () => $"BackendWorker (Bai 8) {StudentInfo.Tag} dang chay.");

app.Run();
