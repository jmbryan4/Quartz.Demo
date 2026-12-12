using Quartz;

namespace Quartz.Demo.Jobs;

[RetryPolicy(0)]
public sealed class ContinuationParentJob(IJobRunStore store) : IJob<JobRequest>
{
    public async ValueTask Execute(IJobExecutionContext context, JobRequest input, CancellationToken cancellationToken = default)
    {
        await store.BeginAttemptAsync(input.Id, "ContinuationParent", cancellationToken);
        if (input.Id.Contains("fail", StringComparison.OrdinalIgnoreCase))
        {
            await store.MarkFailedAsync(input.Id, "parent failed", cancellationToken);
            throw new InvalidOperationException("parent failed");
        }

        await store.MarkSucceededAsync(input.Id, cancellationToken);
    }
}

[RetryPolicy(0)]
public sealed class ContinuationChildJob(IJobRunStore store) : IJob<JobRequest>
{
    public async ValueTask Execute(IJobExecutionContext context, JobRequest input, CancellationToken cancellationToken = default)
    {
        await store.BeginAttemptAsync(input.Id, "ContinuationChild", cancellationToken);
        await store.MarkSucceededAsync(input.Id, cancellationToken);
    }
}
