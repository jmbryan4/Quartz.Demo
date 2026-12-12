using Quartz;

namespace Quartz.Demo.Jobs;

[RetryPolicy(2, "00:00:00.250")]
public sealed class RetryJob(IJobRunStore store) : IJob<JobRequest>
{
    public async ValueTask Execute(IJobExecutionContext context, JobRequest input, CancellationToken cancellationToken = default)
    {
        var attempt = await store.BeginAttemptAsync(input.Id, "Retry", cancellationToken);
        if (attempt < 3)
        {
            await store.MarkFailedAsync(input.Id, $"simulated failure on attempt {attempt}", cancellationToken);
            throw new InvalidOperationException($"simulated failure on attempt {attempt}");
        }

        await store.MarkSucceededAsync(input.Id, cancellationToken);
    }
}
