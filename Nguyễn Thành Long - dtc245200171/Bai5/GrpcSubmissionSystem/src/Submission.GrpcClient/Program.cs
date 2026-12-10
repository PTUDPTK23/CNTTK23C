using EduSubmit.Grpc;
using Grpc.Core;
using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using Grpc.Net.Client;

if (args.Contains("--benchmark", StringComparer.OrdinalIgnoreCase))
{
    var benchmarkGradingUrl = args.SkipWhile(arg => arg != "--benchmark").Skip(1).FirstOrDefault()
        ?? "http://localhost:5101";
    var apiUrl = args.SkipWhile(arg => arg != "--benchmark").Skip(2).FirstOrDefault()
        ?? "http://localhost:5000";
    await RunBenchmark(benchmarkGradingUrl, apiUrl);
    return;
}

if (args.Contains("--watch-demo", StringComparer.OrdinalIgnoreCase))
{
    var watchGradingUrl = args.SkipWhile(arg => arg != "--watch-demo").Skip(1).FirstOrDefault()
        ?? "http://localhost:5101";
    await RunWatchDemo(watchGradingUrl);
    return;
}

var gradingUrl = args.FirstOrDefault() ?? "http://localhost:5101";
var answerText = args.Length >= 2
    ? string.Join(" ", args.Skip(1))
    : "gRPC dung hop dong .proto de tao client stub va server stub.";

using var channel = GrpcChannel.ForAddress(gradingUrl);
var gradingClient = new GradingService.GradingServiceClient(channel);

var request = new GradeSubmissionRequest
{
    SubmissionId = 1001,
    AssignmentId = 1,
    StudentId = "SV001",
    AnswerText = answerText
};

var protobufBytes = request.CalculateSize() + 5;
var reply = await gradingClient.GradeSubmissionAsync(
    request,
    deadline: DateTime.UtcNow.AddSeconds(3));

Console.WriteLine($"SubmissionId: {reply.SubmissionId}");
Console.WriteLine($"Score: {reply.Score}");
Console.WriteLine($"Feedback: {reply.Feedback}");
Console.WriteLine($"Grader: {reply.Grader}");
Console.WriteLine($"Protobuf request size (with 5-byte gRPC frame estimate): {protobufBytes} bytes");

static async Task RunBenchmark(string gradingUrl, string apiUrl)
{
    const int iterations = 100;
    const string answer = "gRPC dung hop dong .proto de tao client stub va server stub.";
    var request = new GradeSubmissionRequest
    {
        SubmissionId = 1001,
        AssignmentId = 1,
        StudentId = "BENCH",
        AnswerText = answer
    };

    var grpcCounter = new ByteCounter();
    using var grpcHandler = CountingHandlerFactory.Create(grpcCounter);
    using var channel = GrpcChannel.ForAddress(
        gradingUrl,
        new GrpcChannelOptions { HttpHandler = grpcHandler });
    var grpc = new GradingService.GradingServiceClient(channel);

    var restCounter = new ByteCounter();
    using var restHandler = CountingHandlerFactory.Create(restCounter);
    using var httpClient = new HttpClient(restHandler);
    var restRequest = new
    {
        submissionId = request.SubmissionId,
        assignmentId = request.AssignmentId,
        studentId = request.StudentId,
        answerText = request.AnswerText
    };

    for (var i = 0; i < 5; i++)
    {
        await grpc.GradeSubmissionAsync(request);
        using var warmup = await httpClient.PostAsJsonAsync(
            $"{apiUrl.TrimEnd('/')}/api/grading",
            restRequest);
        warmup.EnsureSuccessStatusCode();
    }

    var grpcRequestBytes = request.CalculateSize() + 5;
    var grpcReply = await grpc.GradeSubmissionAsync(request);
    var grpcResponseBytes = grpcReply.CalculateSize() + 5;
    var jsonRequestBytes = JsonSerializer.SerializeToUtf8Bytes(restRequest).Length;
    using var sampleResponse = await httpClient.PostAsJsonAsync(
        $"{apiUrl.TrimEnd('/')}/api/grading",
        restRequest);
    sampleResponse.EnsureSuccessStatusCode();
    var sampleJsonReply = await sampleResponse.Content.ReadAsByteArrayAsync();
    var jsonResponseBytes = sampleJsonReply.Length;

    grpcCounter.Reset();
    restCounter.Reset();

    var grpcTimer = Stopwatch.StartNew();
    for (var i = 0; i < iterations; i++)
    {
        await grpc.GradeSubmissionAsync(request);
    }
    grpcTimer.Stop();

    var restTimer = Stopwatch.StartNew();
    for (var i = 0; i < iterations; i++)
    {
        using var response = await httpClient.PostAsJsonAsync(
            $"{apiUrl.TrimEnd('/')}/api/grading",
            restRequest);
        response.EnsureSuccessStatusCode();
        await response.Content.ReadAsByteArrayAsync();
    }
    restTimer.Stop();

    Console.WriteLine($"Iterations: {iterations} (warm-up: 5)");
    Console.WriteLine($"One request payload: JSON {jsonRequestBytes} B; Protobuf+gRPC frame {grpcRequestBytes} B");
    Console.WriteLine($"One response payload: JSON {jsonResponseBytes} B; Protobuf+gRPC frame {grpcResponseBytes} B");
    Console.WriteLine($"REST socket: sent {restCounter.BytesSent} B, received {restCounter.BytesReceived} B, total {restCounter.BytesSent + restCounter.BytesReceived} B, {restTimer.Elapsed.TotalMilliseconds:F1} ms");
    Console.WriteLine($"gRPC socket: sent {grpcCounter.BytesSent} B, received {grpcCounter.BytesReceived} B, total {grpcCounter.BytesSent + grpcCounter.BytesReceived} B, {grpcTimer.Elapsed.TotalMilliseconds:F1} ms");

}

static async Task RunWatchDemo(string gradingUrl)
{
    using var channel = GrpcChannel.ForAddress(gradingUrl);
    var client = new GradingService.GradingServiceClient(channel);
    using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(5));
    using var watch = client.WatchSubmissions(
        new WatchRequest { StudentId = "SV-WATCH" },
        cancellationToken: cancellation.Token);

    await Task.Delay(250, cancellation.Token);
    await client.GradeSubmissionAsync(new GradeSubmissionRequest
    {
        SubmissionId = 9001,
        AssignmentId = 1,
        StudentId = "SV-WATCH",
        AnswerText = "Bai nop tao su kien cho luong WatchSubmissions."
    });

    await foreach (var record in watch.ResponseStream.ReadAllAsync(cancellation.Token))
    {
        Console.WriteLine(
            $"[WatchSubmissions] submission {record.SubmissionId} cua {record.StudentId}: {record.Score} diem");
        break;
    }
}
