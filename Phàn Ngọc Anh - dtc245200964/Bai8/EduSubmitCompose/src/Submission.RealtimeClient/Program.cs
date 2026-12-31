using System.Net.Http.Json;
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR.Client;

var submissionApiUrl = args.Length > 0 ? args[0].TrimEnd('/') : "http://localhost:5200";
var notificationApiUrl = args.Length > 1 ? args[1].TrimEnd('/') : "http://localhost:5300";
var hubUrl = $"{notificationApiUrl}/hubs/submissions";

var tcs = new TaskCompletionSource<SubmissionGradedEvent>(TaskCreationOptions.RunContinuationsAsynchronously);

await using var hub = new HubConnectionBuilder()
    .WithUrl(hubUrl)
    .WithAutomaticReconnect()
    .Build();

hub.On<SubmissionGradedEvent>("SubmissionGraded", evt =>
{
    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] SignalR: submission {evt.SubmissionId} da cham xong, score={evt.Score}");
    tcs.TrySetResult(evt);
});

await hub.StartAsync();
Console.WriteLine($"{StudentInfo.Tag} Da ket noi SignalR: {hubUrl}");

using var http = new HttpClient { BaseAddress = new Uri(submissionApiUrl) };
var payload = new CreateSubmissionRequest(1, StudentInfo.Mssv, "Nop bai tu realtime-client trong Docker Compose.");
var response = await http.PostAsJsonAsync("/api/submissions", payload);
response.EnsureSuccessStatusCode();

var created = await response.Content.ReadFromJsonAsync<SubmissionRecord>()
    ?? throw new InvalidOperationException("Khong doc duoc phan hoi submission.");

await hub.InvokeAsync("JoinSubmissionGroup", created.SubmissionId);
Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Da nop submission {created.SubmissionId}, status={created.Status}. Dang theo doi submission:{created.SubmissionId}, cho toi da 15 giay...");

var completed = await Task.WhenAny(tcs.Task, Task.Delay(TimeSpan.FromSeconds(15)));
if (completed != tcs.Task)
{
    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Het thoi gian cho (15 giay), chua nhan duoc ket qua cham diem cho submission {created.SubmissionId}.");
    return 1;
}

return 0;
