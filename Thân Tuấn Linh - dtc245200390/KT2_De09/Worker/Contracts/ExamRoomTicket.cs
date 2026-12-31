using System.Text.Json.Serialization;

namespace ExamRoomWorker.Contracts;

/// <summary>
/// Thông điệp JSON nhận từ hàng đợi exam.rooms.
/// Phải khớp tên thuộc tính với thông điệp do máy chủ gửi.
/// </summary>
public sealed record ExamRoomTicket(
    [property: JsonPropertyName("ticketCode")] string? TicketCode,
    [property: JsonPropertyName("roomCode")] string? RoomCode,
    [property: JsonPropertyName("tableCount")] int TableCount);
