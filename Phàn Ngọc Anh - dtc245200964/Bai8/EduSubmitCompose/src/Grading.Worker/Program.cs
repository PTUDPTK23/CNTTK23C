using System.Text;
using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var hostName = Environment.GetEnvironmentVariable("RabbitMq__HostName") ?? "localhost";
Console.WriteLine($"{StudentInfo.Tag} Grading.Worker khoi dong tren may {Environment.MachineName}, RabbitMQ={hostName}");

var factory = new ConnectionFactory
{
    HostName = hostName,
    AutomaticRecoveryEnabled = true
};

using var connection = factory.CreateConnection($"Grading.Worker-{StudentInfo.Mssv}");
using var channel = connection.CreateModel();

channel.QueueDeclare(
    queue: RabbitMqNames.GradingJobsQueue,
    durable: true,
    exclusive: false,
    autoDelete: false);

channel.ExchangeDeclare(
    exchange: RabbitMqNames.SubmissionEventsExchange,
    type: ExchangeType.Topic,
    durable: true);

channel.BasicQos(prefetchSize: 0, prefetchCount: 1, global: false);

var consumer = new EventingBasicConsumer(channel);
consumer.Received += (_, ea) =>
{
    var json = Encoding.UTF8.GetString(ea.Body.ToArray());
    var job = JsonSerializer.Deserialize<GradingJobMessage>(json);
    if (job is null)
    {
        channel.BasicAck(ea.DeliveryTag, false);
        return;
    }

    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {StudentInfo.Tag} Dang cham submission {job.SubmissionId} cua {job.StudentId}...");
    Thread.Sleep(2000); // Giả lập chấm bài ~2 giây

    var score = Math.Min(10, Math.Max(5, 8));
    var gradedEvent = new SubmissionGradedEvent(
        job.SubmissionId,
        job.AssignmentId,
        job.StudentId,
        score,
        "Graded",
        DateTimeOffset.UtcNow,
        Environment.MachineName);

    var outBody = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(gradedEvent));
    var props = channel.CreateBasicProperties();
    props.Persistent = true;
    props.ContentType = "application/json";

    channel.BasicPublish(
        exchange: RabbitMqNames.SubmissionEventsExchange,
        routingKey: RabbitMqNames.SubmissionGradedRoutingKey,
        basicProperties: props,
        body: outBody);

    channel.BasicAck(ea.DeliveryTag, false);
    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {StudentInfo.Tag} Da cham xong submission {job.SubmissionId}, score={score}");
};

channel.BasicConsume(queue: RabbitMqNames.GradingJobsQueue, autoAck: false, consumer: consumer);
Console.WriteLine($"{StudentInfo.Tag} Dang cho bai nop tren hang doi {RabbitMqNames.GradingJobsQueue}...");

using var stopEvent = new ManualResetEventSlim(false);
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stopEvent.Set(); };
AppDomain.CurrentDomain.ProcessExit += (_, _) => stopEvent.Set();
stopEvent.Wait();
