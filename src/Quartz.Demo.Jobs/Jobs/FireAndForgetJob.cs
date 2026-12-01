using Quartz;

namespace Quartz.Demo.Jobs;

public sealed class FireAndForgetJob(IJobRunStore store) : IJob<JobRequest>
{
    public async ValueTask Execute(IJobExecutionContext context, JobRequest input, CancellationToken cancellationToken = default)
    {
        if (!await store.TryClaimAsync(input.Id, "FireAndForget", cancellationToken))
        {
            return;
        }

        await store.BeginAttemptAsync(input.Id, "FireAndForget", cancellationToken);
        await store.MarkSucceededAsync(input.Id, cancellationToken);
    }
}
