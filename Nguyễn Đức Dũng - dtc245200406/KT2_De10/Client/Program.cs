using System.Globalization;
using Grpc.Core;
using Grpc.Net.Client;
using WaterApi;

if (args.Length < 2 || !int.TryParse(args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var bottles))
{
    Console.WriteLine("Cách dùng: Client <dia-diem-giao> <so-binh>");
    return 1;
}

var location = args[0];

using var channel = GrpcChannel.ForAddress("http://127.0.0.1:5001");
var client = new Water.WaterClient(channel);

var options = new CallOptions(deadline: DateTime.UtcNow.AddSeconds(3));

try
{
    var reply = await client.RequestWaterAsync(
        new WaterRequest { Location = location, Bottles = bottles },
        options);
    Console.WriteLine($"Mã phiếu: {reply.ReceiptCode}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("Lỗi: Máy chủ không trả lời trong 3 giây (hết hạn gọi).");
    return 2;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Lỗi dữ liệu không hợp lệ: {ex.Status.Detail}");
    return 3;
}
catch (RpcException ex)
{
    Console.WriteLine($"Lỗi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
    return 4;
}
