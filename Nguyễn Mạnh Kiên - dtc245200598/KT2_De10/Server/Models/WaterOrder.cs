namespace Server.Models;

/// <summary>Phiếu giao nước được gửi lên RabbitMQ dưới dạng JSON.</summary>
public sealed record WaterOrder(string Ticket, string Location, int Bottles);
