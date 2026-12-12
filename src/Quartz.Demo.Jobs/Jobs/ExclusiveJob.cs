using Quartz;

namespace Quartz.Demo.Jobs;

[DisallowConcurrentExecution]
public sealed class ExclusiveJob(IJobRunStore store) : IJob
{
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default)
    {
        var id = context.MergedJobDataMap.GetString("id")
            ?? throw new InvalidOperationException("Exclusive job requires an id.");
        var started = DateTimeOffset.UtcNow;
        await store.RecordIntervalStartAsync(id, "Exclusive", started, cancellationToken);
        await store.BeginAttemptAsync(id, "Exclusive", cancellationToken);
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
            await store.MarkSucceededAsync(id, cancellationToken);
        }
        finally
        {
            await store.RecordIntervalEndAsync(id, DateTimeOffset.UtcNow, cancellationToken);
        }
    }
}
