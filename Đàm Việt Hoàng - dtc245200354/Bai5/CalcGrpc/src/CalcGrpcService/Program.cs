using CalcGrpcService.Services;

var builder = WebApplication.CreateBuilder(args);

var hasCustomUrls = args.Any(a => a.StartsWith("--urls", StringComparison.OrdinalIgnoreCase))
                    || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASPNETCORE_URLS"));

if (!hasCustomUrls)
{
    builder.WebHost.UseUrls("http://localhost:5200");
}

// Đăng ký dịch vụ gRPC
builder.Services.AddGrpc();

var app = builder.Build();

// Ánh xạ dịch vụ Calculator vào máy chủ
app.MapGrpcService<CalculatorService>();

// Đường dẫn kiểm tra máy chủ
app.MapGet("/", () => "CalcGrpcService dang chay.");

// Khởi chạy máy chủ
app.Run();
