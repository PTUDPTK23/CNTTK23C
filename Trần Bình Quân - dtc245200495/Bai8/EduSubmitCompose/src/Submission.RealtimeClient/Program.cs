using System.Net.Http.Json;
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR.Client;

var submissionApiUrl = (args.Length >= 1 ? args[0] : "http://localhost:5200").TrimEnd('/');
var notificationApiUrl = (args.Length >= 2 ? args[1] : "http://localhost:5300").TrimEnd('/');
var hubUrl = $"{notificationApiUrl}/hubs/submissions";

await using var connection = new HubConnectionBuilder()
    .WithUrl(hubUrl)
    .Build();

var gradedTcs = new TaskCompletionSource<SubmissionNotification>(TaskCreationOptions.RunContinuationsAsynchronously);
connection.On<SubmissionNotification>("SubmissionGraded", notification =>
{
    gradedTcs.TrySetResult(notification);
});

await connection.StartAsync();
Console.WriteLine($"{StudentInfo.Tag} Da ket noi SignalR: {hubUrl}");

using var http = new HttpClient { BaseAddress = new Uri(submissionApiUrl) };
var request = new SubmitAssignmentRequest(
    AssignmentId: 1,
    StudentId: StudentInfo.Mssv,
    AnswerText: "Docker Compose khoi dong ca he thong phan tan bang mot lenh.");

using var response = await http.PostAsJsonAsync("/api/submissions", request);
response.EnsureSuccessStatusCode();

var accepted = await response.Content.ReadFromJsonAsync<SubmissionAcceptedResponse>()
    ?? throw new InvalidOperationException("Phan hoi rong tu Submission.Api");

Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Da nop submission {accepted.SubmissionId}, status={accepted.Status}");

await connection.InvokeAsync("JoinSubmission", accepted.SubmissionId);
Console.WriteLine($"Dang theo doi submission:{accepted.SubmissionId}, cho toi da 15 giay...");

using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
try
{
    var notification = await gradedTcs.Task.WaitAsync(timeoutCts.Token);
    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] SignalR: submission {notification.SubmissionId} da cham xong, score={notification.Score}");
    return 0;
}
catch (OperationCanceledException)
{
    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] HET GIO: chua nhan duoc ket qua cham cho submission {accepted.SubmissionId} sau 15 giay.");
    return 1;
}
