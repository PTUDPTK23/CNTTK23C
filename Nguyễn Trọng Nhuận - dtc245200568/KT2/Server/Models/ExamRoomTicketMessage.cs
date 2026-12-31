// [THÊM MỚI - Yêu cầu 5] Cấu trúc thông điệp JSON gửi sang RabbitMQ (mã phiếu, mã phòng, số bàn).
using System.Text.Json.Serialization;

namespace Server.Models;

public sealed record ExamRoomTicketMessage(
    [property: JsonPropertyName("ticketId")] string TicketId,
    [property: JsonPropertyName("roomCode")] string RoomCode,
    [property: JsonPropertyName("deskCount")] int DeskCount);
