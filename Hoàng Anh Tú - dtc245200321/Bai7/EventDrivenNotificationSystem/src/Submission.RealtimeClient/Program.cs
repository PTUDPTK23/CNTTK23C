using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR.Client;

var connection = new HubConnectionBuilder()
    .WithUrl("http://localhost:5002/hubs/notifications")
    .WithAutomaticReconnect()
    .Build();

connection.On<SubmissionGradedEvent>("SubmissionGraded", evt =>
{
    Console.WriteLine($"{StudentInfo.Tag} [RealtimeClient] THONG BAO REALTIME: Bai #{evt.SubmissionId} (SV: {evt.StudentId}) dat {evt.Score} diem [{evt.EventId}]");
});

Console.WriteLine($"{StudentInfo.Tag} [RealtimeClient] Dang ket noi SignalR...");
await connection.StartAsync();
Console.WriteLine($"{StudentInfo.Tag} [RealtimeClient] Da ket noi! Nhan Ctrl+C de thoat.");
await Task.Delay(Timeout.InfiniteTimeSpan);