// ===== Bài 7 - PI 7.3: Submission.RealtimeClient =====
// Kết nối SignalR tới Notification.Api (5300) và lắng nghe sự kiện SubmissionGraded.
// Chạy: dotnet run --project src/Submission.RealtimeClient
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR.Client;

var hubUrl = Environment.GetEnvironmentVariable("NotificationHub_Url")
    ?? "http://localhost:5300/hubs/submissions";

await using var connection = new HubConnectionBuilder()
    .WithUrl(hubUrl)
    .WithAutomaticReconnect()
    .Build();

connection.On<SubmissionNotification>("SubmissionGraded", notification =>
{
    Console.WriteLine(
        $"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] REALTIME -> Submission #{notification.SubmissionId} " +
        $"(Student: {notification.StudentId}): Score={notification.Score}, Status={notification.Status}, GradedAt={notification.GradedAt:O}");
});

connection.Reconnecting += error =>
{
    Console.WriteLine($"{StudentInfo.Tag} Dang ket noi lai SignalR... ({error?.Message})");
    return Task.CompletedTask;
};

connection.Reconnected += connectionId =>
{
    Console.WriteLine($"{StudentInfo.Tag} Da ket noi lai SignalR (ConnectionId: {connectionId}).");
    return Task.CompletedTask;
};

Console.WriteLine($"{StudentInfo.Tag} Dang ket noi toi {hubUrl}...");
await connection.StartAsync();
Console.WriteLine($"{StudentInfo.Tag} Da ket noi SignalR (ConnectionId: {connection.ConnectionId}). Dang cho su kien...");
Console.WriteLine($"{StudentInfo.Tag} Nhan Ctrl+C de thoat.");

await Task.Delay(Timeout.InfiniteTimeSpan);