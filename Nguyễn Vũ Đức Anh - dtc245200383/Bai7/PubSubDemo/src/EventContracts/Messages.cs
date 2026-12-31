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

public sealed record DemoEvent(
    string EventId,
    string EventType,
    string Message,
    string Version,
    DateTimeOffset Timestamp);

public static class StudentInfo
{
    public const string Mssv = "dtc245200383";
    public static string Last4 => Mssv[^4..];
    public static string Tag => $"[{Mssv}]";
}
