namespace ExamRoomService.Messages;

/// <summary>
/// Thong diep JSON gui qua RabbitMQ cho moi phieu chuan bi phong thi.
/// </summary>
public sealed record ExamRoomTicketMessage(
    string TicketId,
    string RoomCode,
    int DeskCount);
