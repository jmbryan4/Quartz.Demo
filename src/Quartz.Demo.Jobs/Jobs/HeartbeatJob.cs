using Quartz;

namespace Quartz.Demo.Jobs;

public sealed class HeartbeatJob(IJobRunStore store) : IJob
{
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default)
    {
        var group = context.Trigger.Key.Name;
        var id = $"{group}:{context.FireInstanceId}";
        await store.BeginAttemptAsync(id, "Heartbeat", cancellationToken);
        await store.MarkSucceededAsync(id, cancellationToken);
    }
}
