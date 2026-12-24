using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR.Client;

var hubUrl = Environment.GetEnvironmentVariable("NotificationHub_Url")
             ?? "http://localhost:5300/hubs/notifications";

var connection = new HubConnectionBuilder()
    .WithUrl(hubUrl)
    .WithAutomaticReconnect()
    .Build();

connection.On<SubmissionGradedEvent>("ReceiveNotification", evt =>
{
    Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] THONG BAO REAL-TIME!");
    Console.WriteLine($"   Bai nop : {evt.SubmissionId} | Mon/Bai: {evt.AssignmentId} | SV: {evt.StudentId}");
    Console.WriteLine($"   Diem    : {evt.Score} | Nhan xet: {evt.Feedback}");
    Console.WriteLine($"   EventId : {evt.EventId}");
    Console.WriteLine(new string('-', 60));
});

Console.WriteLine($"{StudentInfo.Tag} Dang ket noi toi {hubUrl}...");
await connection.StartAsync();
Console.WriteLine($"{StudentInfo.Tag} Da ket noi SignalR! Cho thong bao diem (nhan Ctrl+C de dung).");

await Task.Delay(Timeout.InfiniteTimeSpan);