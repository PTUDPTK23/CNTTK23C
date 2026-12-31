// [THÊM MỚI - Yêu cầu 8] Model dùng để giải mã JSON trong Worker (độc lập với Server và .proto).
using System.Text.Json.Serialization;

namespace Worker.Models;

public sealed record ExamRoomTicketMessage(
    [property: JsonPropertyName("ticketId")] string? TicketId,
    [property: JsonPropertyName("roomCode")] string? RoomCode,
    [property: JsonPropertyName("deskCount")] int DeskCount);
