using System.Text;
using Grpc.Core;
using Grpc.Net.Client;
using Test02Starter.Contracts;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

if (args.Length < 2)
{
    Console.WriteLine("Cách dùng: Client <RoomCode> <DeskCount>");
    return;
}

if (!int.TryParse(args[1], out var countValue))
{
    Console.WriteLine("Giá trị DeskCount phải là số nguyên.");
    return;
}

var serverUrl = Environment.GetEnvironmentVariable("SERVER_URL") ?? "http://localhost:5055";
using var channel = GrpcChannel.ForAddress(serverUrl);
var client = new TicketService.TicketServiceClient(channel);

var request = new TicketRequest
{
    RoomCode = args[0],
    DeskCount = countValue
};

try
{
    var reply = await client.PrepareExamRoomAsync(
        request,
        deadline: DateTime.UtcNow.AddSeconds(3));
    Console.WriteLine($"Mã phiếu: {reply.TicketId}");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
{
    Console.WriteLine("Lỗi hết hạn (DeadlineExceeded): Quá 3 giây máy chủ không phản hồi.");
}
catch (RpcException ex) when (ex.StatusCode == StatusCode.InvalidArgument)
{
    Console.WriteLine($"Lỗi dữ liệu không hợp lệ (InvalidArgument): {ex.Status.Detail}");
}
catch (RpcException ex)
{
    Console.WriteLine($"Lỗi gRPC ({ex.StatusCode}): {ex.Status.Detail}");
}
