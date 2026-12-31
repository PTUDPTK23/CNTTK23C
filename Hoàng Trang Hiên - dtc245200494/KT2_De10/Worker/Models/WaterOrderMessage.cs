namespace Worker.Models;

public sealed record WaterOrderMessage(string TicketId, string Location, int Bottles);
