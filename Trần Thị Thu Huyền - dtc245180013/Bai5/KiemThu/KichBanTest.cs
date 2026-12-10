using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

// Chạy từ thư mục KiemThu: dotnet run KichBanTest.cs [--calc]
// Tự khởi động CalcGrpc (:5200), Grading (:5101), API (:5000), sau đó dừng các tiến trình.
var currentDirectory = Directory.GetCurrentDirectory();
var root = Path.GetFileName(currentDirectory).Equals("KiemThu", StringComparison.OrdinalIgnoreCase)
    ? Path.GetFullPath(Path.Combine(currentDirectory, ".."))
    : currentDirectory;
var calcClient = Path.Combine(root, "CalcGrpc", "src", "CalcGrpcClient", "CalcGrpcClient.csproj");
var calcService = Path.Combine(root, "CalcGrpc", "src", "CalcGrpcService", "CalcGrpcService.csproj");
var system = Path.Combine(root, "GrpcSubmissionSystem", "src");
var grader = Path.Combine(system, "Grading.GrpcService", "Grading.GrpcService.csproj");
var api = Path.Combine(system, "Submission.GrpcApi", "Submission.GrpcApi.csproj");
var client = Path.Combine(system, "Submission.GrpcClient", "Submission.GrpcClient.csproj");
var processes = new List<Process>();
var checks = 0;
var failures = new List<string>();
string Assembly(string project) => Path.Combine(Path.GetDirectoryName(project)!, "bin", "Debug", "net11.0", Path.GetFileNameWithoutExtension(project) + ".dll");

Process StartProject(string project, string url, string? gradingUrl = null)
{
    var info = new ProcessStartInfo("dotnet") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(project)! };
    info.ArgumentList.Add(Assembly(project)); info.ArgumentList.Add("--urls"); info.ArgumentList.Add(url);
    info.Environment["ASPNETCORE_URLS"] = url;
    if (gradingUrl is not null) info.Environment["GradingUrl"] = gradingUrl;
    var process = Process.Start(info) ?? throw new InvalidOperationException($"Không khởi động được {project}");
    processes.Add(process);
    return process;
}

async Task WaitForHttp(string url)
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(1) };
    for (var i = 0; i < 60; i++)
    {
        try { using var response = await probe.GetAsync(url); if (response.StatusCode != 0) return; }
        catch (HttpRequestException) { }
        catch (TaskCanceledException) { }
        await Task.Delay(500);
    }
    throw new TimeoutException($"Dịch vụ không sẵn sàng: {url}");
}

async Task WaitForTcp(int port)
{
    for (var i = 0; i < 60; i++)
    {
        foreach (var process in processes.Where(p => p.HasExited))
        {
            var stdout = await process.StandardOutput.ReadToEndAsync();
            var stderr = await process.StandardError.ReadToEndAsync();
            throw new InvalidOperationException($"Dịch vụ đã thoát ({process.ExitCode}). {stdout} {stderr}");
        }
        try { using var tcp = new TcpClient(); await tcp.ConnectAsync("localhost", port); return; }
        catch (SocketException) { await Task.Delay(500); }
    }
    throw new TimeoutException($"gRPC chưa sẵn sàng tại cổng {port}");
}

async Task<(int ExitCode, string Output)> RunClient(string project, params string[] args)
{
    var info = new ProcessStartInfo("dotnet") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
    info.ArgumentList.Add(Assembly(project));
    foreach (var arg in args) info.ArgumentList.Add(arg);
    using var p = Process.Start(info) ?? throw new InvalidOperationException("Không chạy được client");
    var stdout = p.StandardOutput.ReadToEndAsync(); var stderr = p.StandardError.ReadToEndAsync();
    await p.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(20));
    return (p.ExitCode, await stdout + await stderr);
}

void Check(bool pass, string name)
{
    checks++;
    Console.WriteLine($"[{(pass ? "ĐẠT" : "LỖI")}] {checks:00}. {name}");
    if (!pass) failures.Add(name);
}

try
{
    StartProject(calcService, "http://localhost:5200");
    StartProject(grader, "http://localhost:5101");
    StartProject(api, "http://localhost:5000", "http://localhost:5101");
    await WaitForTcp(5200);
    await WaitForTcp(5101);
    await WaitForHttp("http://localhost:5000/");

    // 8 ca CalcGrpc: kết quả unary, mã lỗi, deadline/hủy và hai kiểu streaming.
    var calc = await RunClient(calcClient, "http://localhost:5200");
    Check(calc.ExitCode == 0 && calc.Output.Contains("Add(10, 20) = 30"), "CalcGrpc Add trả 30");
    Check(calc.ExitCode == 0 && calc.Output.Contains("Multiply(7, 8) = 56"), "CalcGrpc Multiply trả 56");
    Check(calc.ExitCode == 0 && calc.Output.Contains("Divide(100, 4) = 25"), "CalcGrpc Divide trả 25");
    Check(calc.Output.Contains("InvalidArgument"), "Chia cho 0 trả InvalidArgument");
    Check(calc.Output.Contains("DeadlineExceeded"), "RPC có deadline quá hạn trả DeadlineExceeded");
    Check(calc.Output.Contains("Cancelled"), "RPC bị hủy trả Cancelled");
    Check(calc.Output.Contains("nhan dong 10") && calc.Output.Contains("7 x 10 = 70"), "Stream bảng 7 có đủ 10 dòng");
    Check(calc.Output.Contains("DeadlineExceeded sau 4 dong"), "Stream bảng 9 dừng sau 4 dòng khi hết deadline");

    using var http = new HttpClient { BaseAddress = new Uri("http://localhost:5000") };
    var home = await http.GetAsync("/");
    Check(home.StatusCode == HttpStatusCode.OK && (await home.Content.ReadAsStringAsync()).Contains("POST /api/submissions"), "REST GET / trả hướng dẫn API");

    async Task<(HttpStatusCode Status, string Body)> Post(string path, object body)
    {
        using var response = await http.PostAsJsonAsync(path, body);
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }
    var valid = await Post("/api/submissions", new { assignmentId = 1, studentId = "SV001", answerText = new string('a', 50) });
    Check(valid.Status == HttpStatusCode.OK && valid.Body.Contains("\"score\":8") && valid.Body.Contains("Grading.GrpcService") && valid.Body.Contains("feedback"), "Bài hợp lệ trả 8 điểm kèm grader và feedback");
    var shortAnswer = await Post("/api/submissions", new { assignmentId = 1, studentId = "SV002", answerText = "ok" });
    Check(shortAnswer.Status == HttpStatusCode.OK && shortAnswer.Body.Contains("\"score\":3"), "Câu trả lời ngắn được 3 điểm");
    var longAnswer = await Post("/api/submissions", new { assignmentId = 1, studentId = "SV003", answerText = new string('b', 80) });
    Check(longAnswer.Status == HttpStatusCode.OK && longAnswer.Body.Contains("\"score\":10"), "Câu trả lời dài được 10 điểm");
    var missing = await Post("/api/submissions", new { assignmentId = 1, studentId = "SV004" });
    Check(missing.Status == HttpStatusCode.OK && missing.Body.Contains("\"score\":3"), "Thiếu answerText được xử lý thành câu rỗng");
    using (var malformed = await http.PostAsync("/api/submissions", new StringContent("{bad json", System.Text.Encoding.UTF8, "application/json")))
        Check(malformed.StatusCode == HttpStatusCode.BadRequest, "JSON sai cú pháp trả 400");

    var restShort = await Post("/api/grading", new { submissionId = 11, assignmentId = 1, studentId = "SV-R1", answerText = "ok" });
    Check(restShort.Status == HttpStatusCode.OK && restShort.Body.Contains("\"score\":3"), "REST grading chấm câu ngắn 3 điểm");
    var restMid = await Post("/api/grading", new { submissionId = 12, assignmentId = 1, studentId = "SV-R2", answerText = new string('m', 20) });
    Check(restMid.Status == HttpStatusCode.OK && restMid.Body.Contains("\"score\":6"), "REST grading chấm câu trung bình 6 điểm");
    var restLong = await Post("/api/grading", new { submissionId = 13, assignmentId = 1, studentId = "SV-R3", answerText = new string('l', 90) });
    Check(restLong.Status == HttpStatusCode.OK && restLong.Body.Contains("\"score\":10"), "REST grading chấm câu dài 10 điểm");
    using (var missingRoute = await http.GetAsync("/khong-ton-tai"))
        Check(missingRoute.StatusCode == HttpStatusCode.NotFound, "Đường dẫn không tồn tại trả 404");

    var grpc = await RunClient(client, "http://localhost:5101");
    Check(grpc.ExitCode == 0 && grpc.Output.Contains("Ket qua gRPC") && grpc.Output.Contains("grader=Grading.GrpcService"), "Client gọi trực tiếp gRPC và nhận kết quả");
    var history = await RunClient(client, "http://localhost:5101", "--history", "SV001");
    Check(history.ExitCode == 0 && history.Output.Contains("Lich su cua SV001: 2 bai"), "BT1 truy vấn lịch sử đúng sinh viên");

    async Task<Process> StartClientLive(params string[] args)
    {
        var info = new ProcessStartInfo("dotnet") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        info.ArgumentList.Add(Assembly(client));
        foreach (var arg in args) info.ArgumentList.Add(arg);
        return Process.Start(info) ?? throw new InvalidOperationException("Không chạy được client streaming");
    }
    using (var watcher = await StartClientLive("http://localhost:5101", "--watch", "SV-WATCH"))
    {
        var ready = await watcher.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(8));
        await Task.Delay(300); // Đợi server đăng ký watcher trước khi phát sinh kết quả.
        await Post("/api/submissions", new { assignmentId = 1, studentId = "SV-WATCH", answerText = "Bai kiem tra watch stream" });
        var line = await watcher.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(8));
        Check(ready?.Contains("Dang theo doi") == true && line?.StartsWith("#") == true, "BT2 đăng ký luồng và nhận bài chấm mới");
        watcher.Kill(true);
    }

    var notificationWatch = await StartClientLive("http://localhost:5101", "--watch-notifications", "SV-NOTI");
    try
    {
        var ready = await notificationWatch.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(8));
        await Task.Delay(300); // Đợi server đăng ký watcher trước khi gửi thông báo.
        var notify = await RunClient(client, "http://localhost:5101", "--notify", "SV-NOTI", "Kiem tra thong bao");
        Check(notify.ExitCode == 0 && notify.Output.Contains("Thong bao duoc chap nhan: True"), "BT4 gửi thông báo và nhận xác nhận");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        var line = await notificationWatch.StandardOutput.ReadLineAsync(timeout.Token);
        Check(ready?.Contains("Dang theo doi") == true && line?.Contains("Kiem tra thong bao") == true, "BT4 stream nhận đúng thông báo");
    }
    finally { if (!notificationWatch.HasExited) notificationWatch.Kill(true); notificationWatch.Dispose(); }

    var unavailableApi = StartProject(api, "http://localhost:5001", "http://localhost:5199");
    await WaitForHttp("http://localhost:5001/");
    using var disconnected = new HttpClient { BaseAddress = new Uri("http://localhost:5001") };
    using (var response = await disconnected.PostAsJsonAsync("/api/submissions", new { assignmentId = 1, studentId = "SV503", answerText = "kiem tra dich vu grpc tat" }))
        Check(response.StatusCode == HttpStatusCode.ServiceUnavailable, "API chuyển lỗi gRPC thành HTTP 503");
    unavailableApi.Kill(true);
    if (checks != 24) throw new InvalidOperationException($"Kịch bản phải có 24 ca, hiện có {checks}.");
    Console.WriteLine($"\nKết quả: {checks - failures.Count}/{checks} ca đạt.");
    if (failures.Count > 0) Environment.ExitCode = 1;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Kịch bản dừng do lỗi: {ex.Message}");
    Environment.ExitCode = 1;
}
finally
{
    foreach (var process in processes)
    {
        try { if (!process.HasExited) process.Kill(true); } catch { }
        process.Dispose();
    }
}
