using Dapper;
using Npgsql;

namespace Quartz.Demo.Jobs;

public sealed class JobRunStore(NpgsqlDataSource dataSource) : IJobRunStore
{
    public async Task EnsureSchemaAsync(CancellationToken cancellationToken = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(cancellationToken);
        await conn.ExecuteAsync(
            """
            CREATE TABLE IF NOT EXISTS demo_job_runs (
              business_id TEXT PRIMARY KEY,
              job_name TEXT NOT NULL,
              attempt INT NOT NULL DEFAULT 0,
              status TEXT NOT NULL,
              started_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
              completed_at TIMESTAMPTZ,
              last_error TEXT
            );

            CREATE TABLE IF NOT EXISTS demo_job_intervals (
              business_id TEXT PRIMARY KEY,
              job_name TEXT NOT NULL,
              started_at TIMESTAMPTZ NOT NULL,
              completed_at TIMESTAMPTZ
            );
            """);
    }

    public async Task<bool> TryClaimAsync(string businessId, string jobName, CancellationToken cancellationToken = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(cancellationToken);
        var inserted = await conn.ExecuteAsync(
            """
            INSERT INTO demo_job_runs (business_id, job_name, attempt, status, started_at)
            VALUES (@businessId, @jobName, 0, 'claimed', NOW())
            ON CONFLICT (business_id) DO NOTHING
            """,
            new { businessId, jobName });
        return inserted == 1;
    }

    public async Task<int> BeginAttemptAsync(string businessId, string jobName, CancellationToken cancellationToken = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(cancellationToken);
        return await conn.ExecuteScalarAsync<int>(
            """
            INSERT INTO demo_job_runs (business_id, job_name, attempt, status, started_at)
            VALUES (@businessId, @jobName, 1, 'started', NOW())
            ON CONFLICT (business_id) DO UPDATE
              SET attempt = demo_job_runs.attempt + 1,
                  status = 'started',
                  last_error = NULL
            RETURNING attempt
            """,
            new { businessId, jobName });
    }

    public async Task MarkSucceededAsync(string businessId, CancellationToken cancellationToken = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(cancellationToken);
        await conn.ExecuteAsync(
            """
            UPDATE demo_job_runs
               SET status = 'succeeded', completed_at = NOW(), last_error = NULL
             WHERE business_id = @businessId
            """,
            new { businessId });
    }

    public async Task MarkFailedAsync(string businessId, string error, CancellationToken cancellationToken = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(cancellationToken);
        await conn.ExecuteAsync(
            """
            UPDATE demo_job_runs
               SET status = 'failed', completed_at = NOW(), last_error = @error
             WHERE business_id = @businessId
            """,
            new { businessId, error });
    }

    public async Task RecordIntervalStartAsync(string businessId, string jobName, DateTimeOffset startedAt, CancellationToken cancellationToken = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(cancellationToken);
        await conn.ExecuteAsync(
            """
            INSERT INTO demo_job_intervals (business_id, job_name, started_at)
            VALUES (@businessId, @jobName, @startedAt)
            """,
            new { businessId, jobName, startedAt });
    }

    public async Task RecordIntervalEndAsync(string businessId, DateTimeOffset completedAt, CancellationToken cancellationToken = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(cancellationToken);
        await conn.ExecuteAsync(
            """
            UPDATE demo_job_intervals
               SET completed_at = @completedAt
             WHERE business_id = @businessId
            """,
            new { businessId, completedAt });
    }

    public async Task<JobRun?> GetAsync(string businessId, CancellationToken cancellationToken = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(cancellationToken);
        return await conn.QuerySingleOrDefaultAsync<JobRun>(
            """
            SELECT business_id AS BusinessId, job_name AS JobName, attempt AS Attempt,
                   status AS Status, started_at AS StartedAt, completed_at AS CompletedAt,
                   last_error AS LastError
              FROM demo_job_runs
             WHERE business_id = @businessId
            """,
            new { businessId });
    }

    public async Task<IReadOnlyList<JobRun>> ListByJobAsync(string jobName, CancellationToken cancellationToken = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await conn.QueryAsync<JobRun>(
            """
            SELECT business_id AS BusinessId, job_name AS JobName, attempt AS Attempt,
                   status AS Status, started_at AS StartedAt, completed_at AS CompletedAt,
                   last_error AS LastError
              FROM demo_job_runs
             WHERE job_name = @jobName
             ORDER BY started_at
            """,
            new { jobName });
        return rows.ToList();
    }

    public async Task<IReadOnlyList<JobInterval>> ListIntervalsAsync(string jobName, CancellationToken cancellationToken = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await conn.QueryAsync<JobInterval>(
            """
            SELECT business_id AS BusinessId, job_name AS JobName,
                   started_at AS StartedAt, completed_at AS CompletedAt
              FROM demo_job_intervals
             WHERE job_name = @jobName
             ORDER BY started_at
            """,
            new { jobName });
        return rows.ToList();
    }

    public async Task<int> CountAsync(string jobName, CancellationToken cancellationToken = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(cancellationToken);
        return await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM demo_job_runs WHERE job_name = @jobName",
            new { jobName });
    }
}
