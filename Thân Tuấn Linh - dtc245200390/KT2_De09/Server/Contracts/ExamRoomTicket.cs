using System.Text.Json.Serialization;

namespace ExamRoomServer.Contracts;

/// <summary>
/// Thông điệp JSON gửi qua RabbitMQ trên hàng đợi exam.rooms.
/// Tên thuộc tính JSON thống nhất với phía Worker (ticketCode, roomCode, tableCount).
/// </summary>
public sealed record ExamRoomTicket(
    [property: JsonPropertyName("ticketCode")] string TicketCode,
    [property: JsonPropertyName("roomCode")] string RoomCode,
    [property: JsonPropertyName("tableCount")] int TableCount);
