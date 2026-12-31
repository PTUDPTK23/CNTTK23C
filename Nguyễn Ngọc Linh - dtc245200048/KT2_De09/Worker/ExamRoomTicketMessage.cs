namespace ExamRoomService.Worker;

/// <summary>
/// Ban sao hop dong JSON phia worker, khop voi thong diep do may chu gui.
/// </summary>
public sealed record ExamRoomTicketMessage(
    string TicketId,
    string RoomCode,
    int DeskCount);
