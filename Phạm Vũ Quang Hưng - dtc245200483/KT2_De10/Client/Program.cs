using System.Text;
using Grpc.Core;
using Grpc.Net.Client;
using WaterDelivery.Grpc;

Console.InputEncoding = Encoding.UTF8;
Console.OutputEncoding = Encoding.UTF8;

string? deliveryLocation;
string? bottleCountInput;

if (args.Length >= 2)
{
    deliveryLocation = args[0];
    bottleCountInput = args[1];
}
else if (args.Length == 1)
{
    Console.Error.WriteLine("Thieu tham so. Su dung: Client <dia diem giao> <so binh> [serverUrl]");
    return 1;
}
else
{
    Console.Write("Nhap dia diem giao: ");
    deliveryLocation = Console.ReadLine();
    if (deliveryLocation is null)
    {
        Console.Error.WriteLine("Su dung: Client <dia diem giao> <so binh> [serverUrl]");
        return 1;
    }

    Console.Write("Nhap so binh: ");
    bottleCountInput = Console.ReadLine();
    if (bottleCountInput is null)
    {
        Console.Error.WriteLine("Su dung: Client <dia diem giao> <so binh> [serverUrl]");
        return 1;
    }
}

if (!int.TryParse(bottleCountInput, out var bottleCount))
{
    Console.Error.WriteLine("Loi nhap lieu: So binh phai la so nguyen.");
    return 1;
}

var serverUrl = args.Length >= 3
    ? args[2]
    : Environment.GetEnvironmentVariable("GRPC_SERVER_URL") ?? "http://localhost:5101";

using var channel = GrpcChannel.ForAddress(serverUrl);
var client = new WaterDeliveryService.WaterDeliveryServiceClient(channel);

try
{
    var reply = await client.RequestWaterAsync(
        new RequestWaterRequest
        {
            DeliveryLocation = deliveryLocation,
            BottleCount = bottleCount
        },
        deadline: DateTime.UtcNow.AddSeconds(3));

    Console.WriteLine($"Yeu cau giao nuoc thanh cong. Ma phieu: {reply.TicketCode}");
    return 0;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.Error.WriteLine($"Loi het han (DeadlineExceeded): Het thoi gian cho 3 giay. Chi tiet: {ex.Status.Detail}");
    return 1;
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.Error.WriteLine($"Loi du lieu khong hop le (InvalidArgument): {ex.Status.Detail}");
    return 1;
}
catch (RpcException ex)
{
    Console.Error.WriteLine($"Loi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
    return 1;
}
