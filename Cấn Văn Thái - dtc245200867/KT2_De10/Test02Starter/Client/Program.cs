using Grpc.Core;
using Grpc.Net.Client;
using OfficeWater;

Console.Write("Nhap dia diem giao: ");
var location = Console.ReadLine() ?? string.Empty;

Console.Write("Nhap so binh: ");
if (!int.TryParse(Console.ReadLine(), out var quantity))
{
    Console.WriteLine("So binh phai la so nguyen.");
    return;
}

using var channel = GrpcChannel.ForAddress("http://localhost:5000");
var client = new WaterDeliveryService.WaterDeliveryServiceClient(channel);

try
{
    // YC 9: Đặt deadline 3 giây cho lời gọi
    var deadline = DateTime.UtcNow.AddSeconds(3);
    var reply = await client.RequestWaterAsync(
        new RequestWaterRequest
        {
            Location = location,
            Quantity = quantity
        },
        deadline: deadline);

    Console.WriteLine($"Gui yeu cau thanh cong! Ma phieu cua ban: {reply.TicketId}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("Loi [DeadlineExceeded]: Yeu cau da het han cho (qua 3 giay).");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Loi du lieu dau vao [InvalidArgument]: {ex.Status.Detail}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.Unavailable)
{
    Console.WriteLine("Loi [Unavailable]: Khong ket noi duoc toi Server.");
}
catch (RpcException ex)
{
    Console.WriteLine($"Loi gRPC [{ex.StatusCode}]: {ex.Status.Detail}");
}