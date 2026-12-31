using System.Net.Http.Json;
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR.Client;

const string NotificationHubUrl = "http://localhost:5300/hubs/submissions";
const string SubmissionApiUrl = "http://localhost:5200";

var builder = new HubConnectionBuilder()
    .WithUrl(NotificationHubUrl)
    .WithAutomaticReconnect();
await using var connection = builder.Build();

var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

// Dang ky ham nhan TRUOC khi StartAsync va truoc khi nop bai
connection.On<SubmissionNotification>("SubmissionGraded", n =>
{
    Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] SignalR: submission {n.SubmissionId} da cham xong, score={n.Score}");
    done.TrySetResult();
});

await connection.StartAsync();
Console.WriteLine($"{StudentInfo.Tag} Da ket noi SignalR: {NotificationHubUrl}");

// Bai lam du dai de ham Grade cho 8 diem (168 ky tu / 20 = 8)
const string baseAnswer = "Bai lam: he phan tan huong su kien dung topic exchange de phat su kien den nhieu subscriber; worker phat submission.graded sau khi cham xong.";
var answerText = baseAnswer.PadRight(168, '.').Substring(0, 168);
var request = new SubmitRequest(AssignmentId: 101, StudentId: StudentInfo.Mssv, AnswerText: answerText);

using var http = new HttpClient { BaseAddress = new Uri(SubmissionApiUrl) };
var response = await http.PostAsJsonAsync("/api/submissions", request);
response.EnsureSuccessStatusCode();
var accepted = await response.Content.ReadFromJsonAsync<SubmissionAcceptedResponse>();
if (accepted is null)
{
    Console.WriteLine($"{StudentInfo.Tag} Khong nhan duoc ma bai nop.");
    return;
}

Console.WriteLine($"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] Da nop submission {accepted.SubmissionId}, status={accepted.Status}");

await connection.InvokeAsync("WatchSubmission", accepted.SubmissionId);
Console.WriteLine($"{StudentInfo.Tag} Dang theo doi submission:{accepted.SubmissionId}, cho toi da 15 giay...");

var timeout = Task.Delay(TimeSpan.FromSeconds(15));
var completed = await Task.WhenAny(done.Task, timeout);
if (completed == timeout && !done.Task.IsCompleted)
{
    Console.WriteLine($"{StudentInfo.Tag} Qua thoi gian cho thong bao SubmissionGraded.");
}
