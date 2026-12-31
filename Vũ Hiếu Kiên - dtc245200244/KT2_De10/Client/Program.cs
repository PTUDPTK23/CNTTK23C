using System.Globalization;
using System.Text;
using Grpc.Core;
using Grpc.Net.Client;
using WaterDelivery.Grpc;

Console.OutputEncoding = Encoding.UTF8;

if (args.Length < 2)
{
    Console.WriteLine("Cach dung: Client <dia diem giao> <so binh> [dia chi may chu]");
    Console.WriteLine("Vi du: Client \"Thu vien\" 3 http://localhost:5200");
    return 1;
}

var location = args[0];
if (!int.TryParse(args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var bottles))
{
    Console.WriteLine("So binh phai la so nguyen.");
    return 1;
}

var serverUrl = args.Length >= 3 ? args[2] : "http://localhost:5200";

using var channel = GrpcChannel.ForAddress(serverUrl);
var client = new WaterService.WaterServiceClient(channel);

try
{
    var reply = await client.RequestWaterAsync(
        new WaterRequest { Location = location, Bottles = bottles },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Ma phieu: {reply.TicketCode}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine($"Loi het han (DeadlineExceeded): qua 3 giay may chu chua phan hoi. {ex.Status.Detail}");
    return 2;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Loi du lieu (InvalidArgument): {ex.Status.Detail}");
    return 3;
}
catch (RpcException ex)
{
    Console.WriteLine($"Loi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
    return 4;
}
