// ===== Bài 7 - PI 7.3: máy khách console - nộp bài qua REST, chờ kết quả qua SignalR (Mã nguồn 7.13) =====
// Chạy (sau khi đã chạy Submission.Api, Grading.Worker, Notification.Api):
//   dotnet run --project src/Submission.RealtimeClient
//   dotnet run --project src/Submission.RealtimeClient -- http://localhost:5200 http://localhost:5300
using System.Net;
using System.Net.Http.Json;
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR.Client;

var submissionApiUrl = args.Length > 0 ? args[0].TrimEnd('/') : "http://localhost:5200";
var notificationApiUrl = args.Length > 1 ? args[1].TrimEnd('/') : "http://localhost:5300";

using var submissionHttp = new HttpClient
{
    BaseAddress = new Uri(submissionApiUrl),
    Timeout = TimeSpan.FromSeconds(30)
};

// Bước 1: mở kết nối SignalR tới Notification.Api (KHÔNG phải tới Submission.Api)
await using var connection = new HubConnectionBuilder()
    .WithUrl($"{notificationApiUrl}/hubs/submissions", options =>
    {
        options.HttpMessageHandlerFactory = handler =>
        {
            if (handler is HttpClientHandler clientHandler)
            {
                clientHandler.ServerCertificateCustomValidationCallback =
                    HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
            }
            return handler;
        };
    })
    .WithAutomaticReconnect()
    .Build();

// Bước 2: đăng ký hàm xử lý TRƯỚC khi có thông báo
var gradedNotification = new TaskCompletionSource<SubmissionNotification>(TaskCreationOptions.RunContinuationsAsynchronously);
connection.On<SubmissionNotification>("SubmissionGraded", notification =>
{
    Console.WriteLine(
        $"{StudentInfo.Tag} [{DateTime.Now:HH:mm:ss}] SignalR: submission {notification.SubmissionId} da cham xong, score={notification.Score}, status={notification.Status}");
    gradedNotification.TrySetResult(notification);
});

try
{
    using var connectCts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
    await connection.StartAsync(connectCts.Token);
    Console.WriteLine($"{StudentInfo.Tag} Da ket noi SignalR: {notificationApiUrl}/hubs/submissions");
}
catch (Exception ex)
{
    Console.WriteLine($"{StudentInfo.Tag} Loi ket noi SignalR ({notificationApiUrl}/hubs/submissions): {ex.GetType().Name} - {ex.Message}");
    if (ex.InnerException is not null)
    {
        Console.WriteLine($"{StudentInfo.Tag} Chi tiet: {ex.InnerException.GetType().Name} - {ex.InnerException.Message}");
    }
    return;
}

// Bước 3: nộp bài qua REST -> 202 + mã bài nộp
var request = new SubmitAssignmentRequest(
    AssignmentId: 1,
    StudentId: StudentInfo.Mssv,
    AnswerText: "Pub/sub giup worker phat su kien ma khong can biet dich vu nao se nhan.");

SubmissionAcceptedResponse? accepted;
try
{
    using var postCts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
    var response = await submissionHttp.PostAsJsonAsync("/api/submissions", request, postCts.Token);
    if (response.StatusCode != HttpStatusCode.Accepted)
    {
        var body = await response.Content.ReadAsStringAsync(postCts.Token);
        Console.WriteLine($"{StudentInfo.Tag} Nop bai that bai: {(int)response.StatusCode} {response.StatusCode} - {body}");
        return;
    }

    accepted = await response.Content.ReadFromJsonAsync<SubmissionAcceptedResponse>(cancellationToken: postCts.Token);
}
catch (Exception ex)
{
Console.WriteLine($"{StudentInfo.Tag} Loi goi REST ({submissionApiUrl}/api/submissions): {ex.GetType().Name} - {ex.Message}");
}