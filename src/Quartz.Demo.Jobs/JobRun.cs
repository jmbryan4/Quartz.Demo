namespace Quartz.Demo.Jobs;

public sealed class JobRun
{
    public string BusinessId { get; init; } = "";
    public string JobName { get; init; } = "";
    public int Attempt { get; init; }
    public string Status { get; init; } = "";
    public DateTimeOffset StartedAt { get; init; }
    public DateTimeOffset? CompletedAt { get; init; }
    public string? LastError { get; init; }
}

public sealed class JobInterval
{
    public string BusinessId { get; init; } = "";
    public string JobName { get; init; } = "";
    public DateTimeOffset StartedAt { get; init; }
    public DateTimeOffset? CompletedAt { get; init; }
}
