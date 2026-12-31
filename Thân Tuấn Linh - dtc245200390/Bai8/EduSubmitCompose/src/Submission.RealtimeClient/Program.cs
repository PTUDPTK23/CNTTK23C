// ===== Bài 8 – PI 8.3: Submission.RealtimeClient trong Docker Compose =====
// Đối số: <submissionApiUrl> <notificationApiUrl>
// Mặc định khi chạy tay: http://localhost:5200 http://localhost:5300
using System.Net.Http.Json;
using System.Text.Json;
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR.Client;

var api = args.Length > 0 ? args[0] : "http://localhost:5200";
var noti = args.Length > 1 ? args[1] : "http://localhost:5300";
var hubUrl = $"{noti}/hubs/submissions";

var connection = new HubConnectionBuilder()
    .WithUrl(hubUrl)
    .Build();

var gradedTcs = new TaskCompletionSource<SubmissionGraded>(TaskCreationOptions.RunContinuationsAsynchronously);
connection.On<SubmissionGraded>("SubmissionGraded", g => gradedTcs.TrySetResult(g));

try
{
    await connection.StartAsync();
}
catch (Exception ex)
{
    Console.WriteLine($"{StudentInfo.Tag} Khong ket noi duoc SignalR {hubUrl}: {ex.Message}");
    return 1;
}
Console.WriteLine($"{StudentInfo.Tag} Da ket noi SignalR: {hubUrl}");

using var http = new HttpClient { BaseAddress = new Uri(api) };
var request = new SubmissionRequest(1, StudentInfo.Mssv, "Docker Compose khoi dong ca he thong bang mot lenh.");
HttpResponseMessage response;
try
{
    response = await http.PostAsJsonAsync("/api/submissions", request);
}
catch (Exception ex)
{
    Console.WriteLine($"{StudentInfo.Tag} Khong goi duoc Submission.Api {api}: {ex.Message}");
    return 1;
}
if (!response.IsSuccessStatusCode)
{
    Console.WriteLine($"{StudentInfo.Tag} Nop bai that bai: HTTP {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
    return 1;
}
var created = await response.Content.ReadFromJsonAsync<SubmissionStatus>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Da nop submission {created!.SubmissionId}, status={created.Status}");

await connection.InvokeAsync("Watch", created.SubmissionId);
Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Dang theo doi submission:{created.SubmissionId}, cho toi da 15 giay...");

var finished = await Task.WhenAny(gradedTcs.Task, Task.Delay(TimeSpan.FromSeconds(15)));
if (finished == gradedTcs.Task)
{
    var g = await gradedTcs.Task;
    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] SignalR: submission {g.SubmissionId} da cham xong, score={g.Score}");
    await connection.StopAsync();
    return 0;
}
Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Qua gio: khong nhan duoc ket qua cham cho submission {created.SubmissionId}");
await connection.StopAsync();
return 1;
