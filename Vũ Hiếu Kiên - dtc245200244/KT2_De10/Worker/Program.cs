using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

Console.OutputEncoding = Encoding.UTF8;

var hostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";
var factory = new ConnectionFactory { HostName = hostName };
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

// Worker co the chay truoc may chu gRPC: tu khai bao hang doi
await channel.QueueDeclareAsync(
    queue: "office.water",
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: null);

var jsonOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, eventArgs) =>
{
    var json = Encoding.UTF8.GetString(eventArgs.Body.Span);

    WaterTicketMessage? ticket;
    try
    {
        ticket = JsonSerializer.Deserialize<WaterTicketMessage>(json, jsonOptions);
    }
    catch (JsonException)
    {
        // JSON sai cu phap: tu choi, khong dua lai vao hang doi
        Console.WriteLine($"[office.water] JSON sai cu phap, nack requeue=false: {json}");
        await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false);
        return;
    }

    if (ticket is null)
    {
        await channel.BasicNackAsync(eventArgs.DeliveryTag, multiple: false, requeue: false);
        return;
    }

    Console.WriteLine($"[office.water] Phieu {ticket.TicketCode} | Dia diem: {ticket.Location} | So binh: {ticket.Bottles}");
    await channel.BasicAckAsync(eventArgs.DeliveryTag, multiple: false);
};

await channel.BasicConsumeAsync(
    queue: "office.water",
    autoAck: false,
    consumer: consumer);

Console.WriteLine($"WaterWorker dang lang nghe hang doi 'office.water' tai RabbitMQ {hostName}. Nhan Ctrl+C de dung.");

var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cts.Cancel();
};

try
{
    await Task.Delay(Timeout.InfiniteTimeSpan, cts.Token);
}
catch (OperationCanceledException)
{
}

sealed record WaterTicketMessage(string TicketCode, string Location, int Bottles);
