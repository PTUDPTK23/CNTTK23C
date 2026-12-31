using System.Net.Http.Json;
using EventDrivenNotificationSystem.Contracts;
using Microsoft.AspNetCore.SignalR.Client;

// Bài 8: địa chỉ hai API truyền vào qua đối số (compose truyền tên service http://notification-api:8080);
// chạy tay không có đối số thì dùng localhost như Bài 7.
var notificationUrl = args.Length > 1 ? args[1] : "http://localhost:5300";
var submissionUrl = args.Length > 0 ? args[0] : "http://localhost:5200";
Console.WriteLine($"{StudentInfo.Tag} Da ket noi SignalR: {notificationUrl}/hubs/submissions");
var notificationReceived = new TaskCompletionSource<SubmissionNotification>(
    TaskCreationOptions.RunContinuationsAsynchronously);
await using var hubConnection = new HubConnectionBuilder()
    .WithUrl($"{notificationUrl}/hubs/submissions")
    .WithAutomaticReconnect()
    .Build();
hubConnection.On<SubmissionNotification>("SubmissionGraded", notification =>
    notificationReceived.TrySetResult(notification));

await hubConnection.StartAsync();
Console.WriteLine($"{StudentInfo.Tag} SignalR connected. Dang theo doi submission:...");

using var httpClient = new HttpClient { BaseAddress = new Uri(submissionUrl) };
using var response = await httpClient.PostAsJsonAsync(
    "/api/submissions",
    new
    {
        AssignmentId = "ASSIGNMENT-01",
        StudentId = StudentInfo.Mssv,
        Content = "Event-driven systems deliver work asynchronously."
    });
response.EnsureSuccessStatusCode();
var submission = await response.Content.ReadFromJsonAsync<SubmissionResponse>();
if (submission is null)
    throw new InvalidOperationException("Submission.Api returned an empty response.");

Console.WriteLine(
    $"{StudentInfo.Tag} SubmissionId {submission.SubmissionId} submitted; status {submission.Status}.");
await hubConnection.InvokeAsync("WatchSubmission", submission.SubmissionId);
Console.WriteLine($"{StudentInfo.Tag} Waiting for grading notification (maximum 15 seconds)...");

try
{
    var notification = await notificationReceived.Task.WaitAsync(TimeSpan.FromSeconds(15));
    Console.WriteLine(
        $"{StudentInfo.Tag} SubmissionId {notification.SubmissionId} graded: Score {notification.Score}, Status {notification.Status}.");
}
catch (TimeoutException)
{
    Console.WriteLine(
        $"{StudentInfo.Tag} Timeout: no grading notification received within 15 seconds for SubmissionId {submission.SubmissionId}.");
}

public sealed record SubmissionResponse(string Mssv, int SubmissionId, string Status);
