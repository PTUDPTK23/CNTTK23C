using System.Collections.Concurrent;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var calls = 0;
var failRemaining = new ConcurrentDictionary<string, int>();

app.MapGet("/", () => Results.Ok(new
{
    service = "BackendWorker",
    student = StudentInfo.Mssv,
    backend = Environment.MachineName,
    processId = Environment.ProcessId,
    calls
}));

app.MapGet("/api/work", (string? taskId, int? failTimes) =>
{
    var id = string.IsNullOrWhiteSpace(taskId) ? "default" : taskId.Trim();
    var count = Interlocked.Increment(ref calls);

    if (failTimes is > 0 && !failRemaining.ContainsKey(id))
    {
        failRemaining[id] = failTimes.Value;
    }

    if (failRemaining.TryGetValue(id, out var rem) && rem > 0)
    {
        failRemaining[id] = rem - 1;
        Console.WriteLine($"{StudentInfo.Tag} BackendWorker GIA LOI task={id}, con lai={rem - 1}, call#{count}");
        return Results.Problem(
            title: "Simulated Backend Failure",
            detail: $"Task {id} failed intentionally (remaining={rem - 1})",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    Console.WriteLine($"{StudentInfo.Tag} BackendWorker OK task={id}, call#{count}, pid={Environment.ProcessId}");
    return Results.Ok(new
    {
        student = StudentInfo.Mssv,
        backend = Environment.MachineName,
        processId = Environment.ProcessId,
        taskId = id,
        calls = count,
        at = DateTimeOffset.UtcNow
    });
});

Console.WriteLine($"{StudentInfo.Tag} BackendWorker dang chay...");
app.Run();