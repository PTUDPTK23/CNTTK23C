using System;
using System.Text.Json;
using System.Threading.Tasks;
using Contracts;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;

var builder = WebApplication.CreateBuilder(args);

// gRPC khong TLS can HTTP/2, cong 5101
builder.WebHost.ConfigureKestrel(o =>
    o.ListenLocalhost(5101, l => l.Protocols = HttpProtocols.Http2));

builder.Services.AddGrpc();                 // YC2

var app = builder.Build();
app.MapGrpcService<WaterOfficeService>();         // YC2
app.Run();

public class WaterOfficeService : WaterOffice.WaterOfficeBase
{
    private const string QueueName = "office.water";

    public override async Task<RequestWaterReply> RequestWater(
        RequestWaterRequest request, ServerCallContext context)
    {
        //await Task.Delay(5000); //YC9
        // YC4: kiem tra truoc khi gui
        if (string.IsNullOrWhiteSpace(request.Location) || request.BottleCount < 1)
            throw new RpcException(new Status(StatusCode.InvalidArgument,
                "Dia diem khong duoc trong va so binh phai >= 1."));

        // YC5: ma phieu moi + JSON
        var ticketId = Guid.NewGuid().ToString("N");
        var body = JsonSerializer.SerializeToUtf8Bytes(
            new Ticket(ticketId, request.Location, request.BottleCount));

        // YC6: khai bao hang doi, gui qua default exchange
        var factory = new ConnectionFactory { HostName = "localhost" };
        await using var connection = await factory.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();
        await channel.QueueDeclareAsync(queue: QueueName, durable: true,
            exclusive: false, autoDelete: false);
        await channel.BasicPublishAsync(exchange: string.Empty,
            routingKey: QueueName, body: body);

        // Gui xong thi moi tra ve, dung chinh ma da gui
        return new RequestWaterReply { TicketId = ticketId };
    }
}

public record Ticket(string TicketId, string Location, int BottleCount);
