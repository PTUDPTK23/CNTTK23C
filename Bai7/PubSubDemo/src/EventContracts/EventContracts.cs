namespace EventContracts;

public static class EventNames
{
    public const string Exchange = "demo.events";
}

public static class RoutingKeys
{
    public const string OrderCreated = "order.created";
    public const string OrderPaid = "order.paid";
    public const string OrderShipped = "order.shipped";
    public const string UserRegistered = "user.registered";
    public const string UserUpdated = "user.updated";
}

// Su kien v1.0
public sealed record DemoEvent(
    string EventId,
    string EventType,
    string Message,
    string Version,
    DateTimeOffset Timestamp);

// Su kien v2.0: them truong Priority de minh hoa tuong thich tien (forward compatibility)
// subscriber cu doc DemoEvent se bo qua truong khong quen biet Priority.
public sealed record DemoEventV2(
    string EventId,
    string EventType,
    string Message,
    string Version,
    DateTimeOffset Timestamp,
    string Priority);
