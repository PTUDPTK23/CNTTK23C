using System.Globalization;
using System.Text;
using Grpc.Core;
using Grpc.Net.Client;
using WaterDelivery;

Console.OutputEncoding = Encoding.UTF8;

const string defaultServerUrl = "http://localhost:5000";
const int deadlineSeconds = 3;

var serverUrl = Environment.GetEnvironmentVariable("WATER_SERVER_URL") ?? defaultServerUrl;

var (location, bottles) = ReadInput(args);

Console.WriteLine($"Đang gửi yêu cầu: địa điểm \"{location}\", số bình {bottles}...");

using var channel = GrpcChannel.ForAddress(serverUrl);
var client = new WaterService.WaterServiceClient(channel);

var request = new WaterRequest
{
    Location = location,
    Bottles = bottles,
};

try
{
    // Deadline 3 giây: nếu server không trả lời kịp, lời gọi bị hủy với DeadlineExceeded.
    var reply = await client.RequestWaterAsync(request, deadline: DateTime.UtcNow.AddSeconds(deadlineSeconds));
    Console.WriteLine($"Mã phiếu: {reply.Ticket}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine($"Lỗi hết hạn chờ: server không phản hồi trong {deadlineSeconds} giây (DeadlineExceeded).");
    Environment.ExitCode = 1;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Lỗi dữ liệu (InvalidArgument): {ex.Status.Detail}");
    Environment.ExitCode = 1;
}
catch (RpcException ex)
{
    Console.WriteLine($"Lỗi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
    Environment.ExitCode = 1;
}

static (string Location, int Bottles) ReadInput(string[] args)
{
    // Ưu tiên tham số dòng lệnh: Client "<địa điểm>" <số bình>.
    if (args.Length >= 2)
    {
        return (args[0], ParseBottles(args[1]));
    }

    string location;
    if (args.Length == 1)
    {
        location = args[0];
    }
    else
    {
        Console.Write("Nhập địa điểm giao: ");
        location = Console.ReadLine() ?? string.Empty;
    }

    Console.Write("Nhập số bình nước: ");
    var bottlesText = Console.ReadLine();

    return (location, ParseBottles(bottlesText));
}

// Giá trị không phải số nguyên được quy về 0 để server trả về InvalidArgument,
// nhờ vậy client luôn hiển thị thông báo lỗi dữ liệu thống nhất từ server.
static int ParseBottles(string? text)
{
    return int.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
        ? value
        : 0;
}
