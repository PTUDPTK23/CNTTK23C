using Grpc.Core;
using Grpc.Net.Client;
using OfficeWater;

Console.OutputEncoding = System.Text.Encoding.UTF8;
if (args.Length != 2 || !int.TryParse(args[1], out int bottleCount))
{
    Console.Error.WriteLine("Cách chạy: dotnet run --project Client -- \"Phòng A101\" 3");
    return 1;
}

using var channel = GrpcChannel.ForAddress("http://localhost:5010");
var client = new WaterDelivery.WaterDeliveryClient(channel);
var request = new WaterRequest { Location = args[0], BottleCount = bottleCount };

try
{
    var reply = await client.RequestWaterAsync(request, deadline: DateTime.UtcNow.AddSeconds(3));
    Console.WriteLine($"Mã phiếu: {reply.TicketId}");
    return 0;
}
catch (RpcException ex)
{
    string message = ex.StatusCode switch
    {
        StatusCode.InvalidArgument => $"Dữ liệu không hợp lệ (InvalidArgument): {ex.Status.Detail}",
        StatusCode.DeadlineExceeded => "Hết thời gian chờ sau 3 giây (DeadlineExceeded).",
        _ => $"Lỗi gRPC ({ex.StatusCode}): {ex.Status.Detail}"
    };
    Console.Error.WriteLine(message);
    return 1;
}
