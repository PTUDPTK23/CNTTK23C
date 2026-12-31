namespace Worker.Models;

public sealed record WaterTicketMessage(
    string TicketCode,
    string DeliveryLocation,
    int BottleCount);
