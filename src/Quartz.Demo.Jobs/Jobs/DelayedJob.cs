using Quartz;

namespace Quartz.Demo.Jobs;

public sealed class DelayedJob(IJobRunStore store) : IJob<JobRequest>
{
    public async ValueTask Execute(IJobExecutionContext context, JobRequest input, CancellationToken cancellationToken = default)
    {
        if (!await store.TryClaimAsync(input.Id, "Delayed", cancellationToken))
        {
            return;
        }

        await store.BeginAttemptAsync(input.Id, "Delayed", cancellationToken);
        await store.MarkSucceededAsync(input.Id, cancellationToken);
    }
}
