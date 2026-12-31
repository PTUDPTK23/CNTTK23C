using System.Text;
using Grpc.Core;
using Grpc.Net.Client;
using WaterDelivery;

Console.InputEncoding = Encoding.UTF8;
Console.OutputEncoding = Encoding.UTF8;


// Câu 3: Nhận địa điểm giao và số bình từ dòng lệnh
string location;
int bottles;

if (args.Length == 0)
{
    Console.Write("Nhập địa điểm giao: ");
    location = Console.ReadLine() ?? string.Empty;

    Console.Write("Nhập số bình: ");
    if (!int.TryParse(Console.ReadLine(), out bottles))
    {
        Console.WriteLine("Số bình phải là số nguyên.");
        return;
    }
}
else if (args.Length >= 2 && int.TryParse(args[^1], out bottles))
{
    location = args.Length == 2 ? args[0] : string.Join(" ", args[..^1]);
}
else
{
    Console.WriteLine("Cách dùng: dotnet run -- \"<địa điểm giao>\" <số bình>");
    return;
}


// Câu 3 & Câu 9: Tạo client stub, đặt deadline 3 giây và gọi RequestWater
using var channel = GrpcChannel.ForAddress("http://localhost:5000");
var client = new WaterService.WaterServiceClient(channel);

try
{
    var reply = await client.RequestWaterAsync(
        new WaterRequest
        {
            Location = location,
            Bottles = bottles
        },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Mã phiếu nhận được: {reply.TicketId}");
}


// Câu 9: Bắt RpcException, phân biệt lỗi hết hạn (DeadlineExceeded) với lỗi dữ liệu (InvalidArgument)
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("Lỗi hết hạn (DeadlineExceeded): Quá thời gian chờ 3 giây.");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Lỗi dữ liệu (InvalidArgument): {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.WriteLine($"Lỗi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
}
