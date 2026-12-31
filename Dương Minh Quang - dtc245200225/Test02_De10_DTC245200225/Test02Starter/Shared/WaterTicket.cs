namespace OfficeWater;

public record WaterTicket(string TicketId, string Location, int BottleCount)
{
    public const string QueueName = "office.water";
}
