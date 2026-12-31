// ===== Bài 8 – E6: Client nộp bài & nhận thông báo chấm điểm realtime qua SignalR =====
// Chạy: docker compose run --rm realtime-client
using System.Net.Http.Json;
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR.Client;

var submissionApiUrl = args.Length > 0 ? args[0].TrimEnd('/') : "http://localhost:5200";
var notificationApiUrl = args.Length > 1 ? args[1].TrimEnd('/') : "http://localhost:5300";
var hubUrl = Environment.GetEnvironmentVariable("Notification_HubUrl")
    ?? $"{notificationApiUrl}/hubs/submissions";

var tcs = new TaskCompletionSource<SubmissionNotification>(TaskCreationOptions.RunContinuationsAsynchronously);

await using var connection = new HubConnectionBuilder()
    .WithUrl(hubUrl)
    .WithAutomaticReconnect()
    .Build();

connection.On<SubmissionNotification>("SubmissionGraded", notification =>
{
    Console.WriteLine(
        $"[{DateTime.Now:HH:mm:ss}] SignalR: submission {notification.SubmissionId} da cham xong, score={notification.Score}");
    tcs.TrySetResult(notification);
});

await connection.StartAsync();
Console.WriteLine($"{StudentInfo.Tag} Da ket noi SignalR: {hubUrl}");

using var http = new HttpClient { BaseAddress = new Uri(submissionApiUrl) };
var submitRes = await http.PostAsJsonAsync("/api/submissions", new SubmitAssignmentRequest(
    AssignmentId: 1,
    StudentId: StudentInfo.Mssv,
    AnswerText: "Docker Compose khoi dong ca he thong bang mot lenh."));
submitRes.EnsureSuccessStatusCode();

var accepted = await submitRes.Content.ReadFromJsonAsync<SubmissionAcceptedResponse>();
if (accepted is null) return 1;

Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Da nop submission {accepted.SubmissionId}, status={accepted.Status}");
await connection.InvokeAsync("JoinSubmission", accepted.SubmissionId);
Console.WriteLine($"Dang theo doi submission:{accepted.SubmissionId}, cho toi da 15 giay...");

var completed = await Task.WhenAny(tcs.Task, Task.Delay(TimeSpan.FromSeconds(15)));
if (completed != tcs.Task)
{
    Console.WriteLine($"Qua thoi gian cho (15s) cho submission {accepted.SubmissionId}.");
    return 1;
}

return 0;
