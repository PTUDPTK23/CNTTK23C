namespace EventContracts;

public static class EventNames
{
    public const string Exchange = "demo.events";
}

public static class RoutingKeys
{
    // order.* - moi su kien ve don hang
    public const string OrderCreated = "order.created";
    public const string OrderPaid = "order.paid";
    public const string OrderShipped = "order.shipped";

    // user.* - moi su kien ve nguoi dung
    public const string UserRegistered = "user.registered";
    public const string UserUpdated = "user.updated";
}

public sealed record DemoEvent(
    string EventId,     // EVT-0406-a1b2c3
    string EventType,   // thuong = routing key
    string Message,
    string Version,     // "1.0", "2.0"
    DateTimeOffset Timestamp);
