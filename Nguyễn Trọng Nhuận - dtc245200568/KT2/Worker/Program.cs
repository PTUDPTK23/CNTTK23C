// [ĐÃ SỬA - Yêu cầu 7] Đăng ký Worker chạy nền độc lập, đọc cấu hình RabbitMQ từ appsettings.json.
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Worker;

// [Hỗ trợ] Hiển thị tiếng Việt UTF-8 đúng dấu trên console Windows.
Console.OutputEncoding = Encoding.UTF8;

// [ĐÃ SỬA - Hỗ trợ] Đặt ContentRootPath về thư mục chạy để luôn tìm thấy appsettings.json.
var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});

// [THÊM MỚI - Yêu cầu 7] Nạp cấu hình RabbitMQ và đăng ký ExamRoomWorker chạy dạng HostedService.
var rabbitMqOptions = builder.Configuration
    .GetSection(RabbitMqOptions.SectionName)
    .Get<RabbitMqOptions>() ?? new RabbitMqOptions();

builder.Services.AddSingleton(rabbitMqOptions);
builder.Services.AddHostedService<ExamRoomWorker>();

using var host = builder.Build();
host.Run();
