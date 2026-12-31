public override async Task<WaterReply> RequestWater(WaterRequest request, ServerCallContext context)
{
    await Task.Delay(4000, context.CancellationToken);
    if (string.IsNullOrWhiteSpace(request.Location))
        throw new RpcException(new Status(StatusCode.InvalidArgument, "Địa điểm giao không được để trống."));

    if (request.Bottles < 1)
        throw new RpcException(new Status(StatusCode.InvalidArgument, "Số bình phải >= 1."));

    // TẠM THỜI để test DeadlineExceeded (3s) -> test xong nhớ xóa dòng này
    await Task.Delay(4000, context.CancellationToken);

    var ticketId = $"WTR-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..6].ToUpper()}";
    var payload = new
    {
        TicketId = ticketId,
        Location = request.Location.Trim(),
        Bottles = request.Bottles
    };

    var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload));

    await using var connection = await _factory.CreateConnectionAsync(context.CancellationToken);
    await using var channel = await connection.CreateChannelAsync(cancellationToken: context.CancellationToken);

    await channel.QueueDeclareAsync(
        queue: QueueName,
        durable: true,
        exclusive: false,
        autoDelete: false,
        arguments: null,
        cancellationToken: context.CancellationToken);

    await channel.BasicPublishAsync(
        exchange: string.Empty,
        routingKey: QueueName,
        mandatory: false,
        body: body,
        cancellationToken: context.CancellationToken);

    return new WaterReply { TicketId = ticketId };
}