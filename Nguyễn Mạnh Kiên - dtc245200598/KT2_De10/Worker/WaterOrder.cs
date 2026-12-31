namespace Worker;

/// <summary>Phiếu giao nước nhận từ queue office.water (khớp JSON do Server gửi).</summary>
public sealed record WaterOrder(string Ticket, string Location, int Bottles);
