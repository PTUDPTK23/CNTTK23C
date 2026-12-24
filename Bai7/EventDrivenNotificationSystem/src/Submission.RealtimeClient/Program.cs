using System.Net.Http.Json;
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR.Client;

using var http = new HttpClient { BaseAddress = new Uri("http://localhost:5200") };

await using var connection = new HubConnectionBuilder()
    .WithUrl("http://localhost:5300/hubs/submissions")       // (1) SignalR tới Notification.Api
    .WithAutomaticReconnect()
    .Build();

var done = new TaskCompletionSource<SubmissionNotification>(TaskCreationOptions.RunContinuationsAsynchronously);

// (2) Đăng ký hàm nhận TRƯỚC StartAsync và trước khi nộp bài
connection.On<SubmissionNotification>("SubmissionGraded", n =>
{
    Console.WriteLine($"{RabbitMqConnection.Stamp()} SignalR: submission {n.SubmissionId} " +
                      $"da cham xong, score={n.Score}");
    done.TrySetResult(n);
});

await connection.StartAsync();
Console.WriteLine($"{RabbitMqConnection.Stamp()} Da ket noi SignalR /hubs/submissions");

var answer = args.Length > 0 ? string.Join(" ", args) : $"Bai lam cua {StudentInfo.Mssv}";
var request = new SubmitSubmissionRequest(1, StudentInfo.Mssv, answer);

// (3) Nộp bài bằng REST tới Submission.Api :5200
var res = await http.PostAsJsonAsync("/api/submissions", request);
if (!res.IsSuccessStatusCode)
{
    Console.WriteLine($"{RabbitMqConnection.Stamp()} POST /api/submissions that bai: {(int)res.StatusCode}");
    return;
}

var accepted = await res.Content.ReadFromJsonAsync<SubmissionAcceptedResponse>();
Console.WriteLine($"{RabbitMqConnection.Stamp()} Da nop submission {accepted!.SubmissionId}, status={accepted.Status}");

// (4) Có mã bài nộp rồi mới xin vào nhóm submission:{mã}
await connection.InvokeAsync("WatchSubmission", accepted.SubmissionId);
Console.WriteLine($"{RabbitMqConnection.Stamp()} Da vao nhom {SubmissionGroups.ForSubmission(accepted.SubmissionId)}, dang cho diem...");

// (5) Chờ tối đa 15 giây; worker chấm ~2 giây thì nhận ngay
var received = await Task.WhenAny(done.Task, Task.Delay(TimeSpan.FromSeconds(15))) == done.Task;
if (!received)
{
    // Dòng này là dấu hiệu mong đợi ở PT3 (worker gõ sai routing key)
    Console.WriteLine($"{RabbitMqConnection.Stamp()} Qua thoi gian 15s, khong nhan duoc thong bao " +
                      $"cho submission {accepted.SubmissionId}");
}

await connection.StopAsync();
