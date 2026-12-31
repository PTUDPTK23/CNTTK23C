using System.Net;
using System.Net.Http.Json;
using EduSubmit.Contracts;
using Microsoft.AspNetCore.SignalR.Client;

var api = args.ElementAtOrDefault(0) ?? "http://localhost:5200";
var noti = args.ElementAtOrDefault(1) ?? "http://localhost:5300";
using var http = new HttpClient { BaseAddress = new Uri(api) };
await using var hub = new HubConnectionBuilder()
    .WithUrl($"{noti.TrimEnd('/')}/hubs/submissions")
    .WithAutomaticReconnect().Build();

string tag = StudentInfo.Tag;
var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
hub.On<SubmissionNotification>("SubmissionGraded", item =>
{
    Console.WriteLine($"{tag} [{DateTime.Now:HH:mm:ss}] SignalR: submission {item.SubmissionId} da cham xong, score={item.Score}");
    done.TrySetResult();
});
await hub.StartAsync();
Console.WriteLine($"{tag} Da ket noi SignalR: {noti}/hubs/submissions");

var request = new SubmitAssignmentRequest(1, StudentInfo.Mssv,
    "Pub/sub giup worker phat su kien ma khong can biet dich vu nao se nhan.");
using var response = await http.PostAsJsonAsync("/api/submissions", request);
if (response.StatusCode != HttpStatusCode.Accepted)
{
    Console.WriteLine($"{tag} Nop bai that bai: {(int)response.StatusCode}");
    return 1;
}

var accepted = (await response.Content.ReadFromJsonAsync<SubmissionAcceptedResponse>())!;
int id = accepted.SubmissionId;
Console.WriteLine($"{tag} [{DateTime.Now:HH:mm:ss}] Da nop submission {id}, status={accepted.Status}");
hub.Reconnected += _ => hub.InvokeAsync("WatchSubmission", id);
await hub.InvokeAsync("WatchSubmission", id);
Console.WriteLine($"{tag} Dang theo doi submission:{id}, cho toi da 15 giay...");
try
{
    await done.Task.WaitAsync(TimeSpan.FromSeconds(15));
    return 0;
}
catch (TimeoutException)
{
    Console.WriteLine($"{tag} [{DateTime.Now:HH:mm:ss}] Qua thoi gian cho thong bao SubmissionGraded.");
    return 2;
}
