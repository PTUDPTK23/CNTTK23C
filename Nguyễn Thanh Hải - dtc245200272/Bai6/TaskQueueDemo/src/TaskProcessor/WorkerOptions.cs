namespace TaskProcessor;

public sealed class WorkerOptions
{
    public string Name { get; set; } = "worker-1";
    public int DelaySeconds { get; set; } = 2;
    public int PrefetchCount { get; set; } = 1;
}
