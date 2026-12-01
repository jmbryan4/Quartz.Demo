namespace Quartz.Demo.Jobs;

public interface IJobRunStore
{
    Task EnsureSchemaAsync(CancellationToken cancellationToken = default);
    Task<bool> TryClaimAsync(string businessId, string jobName, CancellationToken cancellationToken = default);
    Task<int> BeginAttemptAsync(string businessId, string jobName, CancellationToken cancellationToken = default);
    Task MarkSucceededAsync(string businessId, CancellationToken cancellationToken = default);
    Task MarkFailedAsync(string businessId, string error, CancellationToken cancellationToken = default);
    Task RecordIntervalStartAsync(string businessId, string jobName, DateTimeOffset startedAt, CancellationToken cancellationToken = default);
    Task RecordIntervalEndAsync(string businessId, DateTimeOffset completedAt, CancellationToken cancellationToken = default);
    Task<JobRun?> GetAsync(string businessId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<JobRun>> ListByJobAsync(string jobName, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<JobInterval>> ListIntervalsAsync(string jobName, CancellationToken cancellationToken = default);
    Task<int> CountAsync(string jobName, CancellationToken cancellationToken = default);
}
