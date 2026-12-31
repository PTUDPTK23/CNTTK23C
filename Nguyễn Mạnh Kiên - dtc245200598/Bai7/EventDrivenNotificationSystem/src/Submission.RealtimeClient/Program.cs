// ===== Bước 7: Client nhận thông báo chấm điểm realtime qua SignalR =====
// Chạy: dotnet run --project src/Submission.RealtimeClient
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR.Client;

var hubUrl = Environment.GetEnvironmentVariable("Notification_HubUrl")
    ?? "http://localhost:5300/hubs/submissions";

await using var connection = new HubConnectionBuilder()
    .WithUrl(hubUrl)
    .WithAutomaticReconnect()
    .Build();

connection.On<SubmissionNotification>("SubmissionGraded", notification =>
{
    Console.WriteLine(
        $"{StudentInfo.Tag} [REALTIME {DateTime.Now:HH:mm:ss}] Bai {notification.SubmissionId} da cham xong! " +
        $"Status={notification.Status}, Score={notification.Score}");
});

await connection.StartAsync();
await connection.InvokeAsync("JoinStudent", StudentInfo.Mssv);

Console.WriteLine($"{StudentInfo.Tag} Da ket noi SignalR: {hubUrl}");
Console.WriteLine($"{StudentInfo.Tag} Dang cho thong bao cho sinh vien {StudentInfo.Mssv}...");
Console.WriteLine("Nhan Ctrl+C de thoat.");

await Task.Delay(Timeout.InfiniteTimeSpan);