using EventContracts;
using RabbitMQ.Client;

var factory = new ConnectionFactory
{
    HostName = "localhost",
    ClientProvidedName = $"EventPublisher-{StudentInfo.Mssv}"
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

await channel.ExchangeDeclareAsync(
    exchange: EventNames.Exchange,
    type: ExchangeType.Topic,
    durable: true,
    autoDelete: false,
    arguments: null);

Console.WriteLine($"{StudentInfo.Tag} Da khai bao exchange {EventNames.Exchange} (topic).");
Console.WriteLine("Nhan Enter de thoat...");
Console.ReadLine();
