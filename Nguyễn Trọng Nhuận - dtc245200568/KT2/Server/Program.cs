// [ĐÃ SỬA - Yêu cầu 2 & 6] Khởi tạo Server gRPC, cấu hình HTTP/2 và đăng ký RabbitMqPublisher.
using System.Text;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Server.Services;

// [Hỗ trợ] Hiển thị tiếng Việt UTF-8 đúng dấu trên console Windows.
Console.OutputEncoding = Encoding.UTF8;

// [ĐÃ SỬA - Hỗ trợ] Đặt ContentRootPath về thư mục chạy để luôn đọc đúng appsettings.json dù gọi từ đâu.
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});

// [THÊM MỚI - Yêu cầu 2] Ép Kestrel dùng HTTP/2 để chấp nhận cuộc gọi gRPC không TLS (h2c) ở http://localhost:5000.
builder.WebHost.ConfigureKestrel(options =>
{
    options.ConfigureEndpointDefaults(listenOptions =>
    {
        listenOptions.Protocols = HttpProtocols.Http2;
    });
});

// [THÊM MỚI - Yêu cầu 6] Nạp cấu hình RabbitMQ từ appsettings.json và đăng ký bộ gửi thông điệp.
var rabbitMqOptions = builder.Configuration
    .GetSection(RabbitMqOptions.SectionName)
    .Get<RabbitMqOptions>() ?? new RabbitMqOptions();

builder.Services.AddSingleton(rabbitMqOptions);
builder.Services.AddSingleton<IExamRoomPublisher, RabbitMqPublisher>();

// [THÊM MỚI - Yêu cầu 2] Đăng ký dịch vụ gRPC.
builder.Services.AddGrpc();

var app = builder.Build();

// [THÊM MỚI - Yêu cầu 2] Ánh xạ ExamRoomGrpcService vào pipeline ASP.NET Core.
app.MapGrpcService<ExamRoomGrpcService>();
app.MapGet("/", () => "Dich vu gRPC PrepareExamRoom dang hoat dong. Hay goi bang gRPC client.");

app.Run();
