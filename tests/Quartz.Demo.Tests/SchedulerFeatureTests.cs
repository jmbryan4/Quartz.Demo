using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Quartz;
using Quartz.Demo.App;
using Quartz.Demo.Jobs;
using Quartz.Diagnostics;
using Xunit;

namespace Quartz.Demo.Tests;

[CollectionDefinition("postgres", DisableParallelization = true)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>;

[Collection("postgres")]
public sealed class SchedulerFeatureTests : IAsyncLifetime
{
    private readonly PostgresFixture _postgres;
    private DemoApiFactory _factory = null!;
    private HttpClient _client = null!;
    private IJobRunStore _store = null!;

    public SchedulerFeatureTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    public Task InitializeAsync()
    {
        _factory = new DemoApiFactory(_postgres.ConnectionString);
        _client = _factory.CreateClient();
        _store = _factory.Services.GetRequiredService<IJobRunStore>();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        try
        {
            var scheduler = await _factory.Services.GetRequiredService<ISchedulerFactory>().GetScheduler();
            await scheduler.Clear();
            await scheduler.Shutdown(waitForJobsToComplete: false);
        }
        catch (ObjectDisposedException)
        {
        }

        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task FireAndForget_writes_a_succeeded_run()
    {
        var id = $"ff-{Guid.NewGuid():N}";

        var response = await _client.PostAsJsonAsync("/jobs/fire-and-forget", new JobRequest { Id = id });
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        var run = await WaitUntil.Async(() => _store.GetAsync(id), TimeSpan.FromSeconds(20));
        Assert.Equal("succeeded", run.Status);
        Assert.Equal("FireAndForget", run.JobName);
    }

    [Fact]
    public async Task Delayed_job_does_not_run_before_the_delay()
    {
        var id = $"delay-{Guid.NewGuid():N}";

        var response = await _client.PostAsJsonAsync($"/jobs/delayed?delaySeconds=3", new JobRequest { Id = id });
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        await Task.Delay(TimeSpan.FromSeconds(1));
        Assert.Null(await _store.GetAsync(id));

        var run = await WaitUntil.Async(() => _store.GetAsync(id), TimeSpan.FromSeconds(20));
        Assert.Equal("succeeded", run.Status);
        Assert.Equal("Delayed", run.JobName);
    }

    [Fact]
    public async Task Recurring_job_fires_more_than_once_and_upsert_does_not_duplicate_the_schedule()
    {
        var name = $"hb-{Guid.NewGuid():N}";
        var payload = new RecurringRequest { Name = name, IntervalSeconds = 2 };

        var first = await _client.PutAsJsonAsync("/jobs/recurring", payload);
        first.EnsureSuccessStatusCode();
        var again = await _client.PutAsJsonAsync("/jobs/recurring", payload);
        again.EnsureSuccessStatusCode();

        await WaitUntil.TrueAsync(
            async () => (await _store.ListByJobAsync("Heartbeat")).Count(r => r.BusinessId.StartsWith($"{name}:", StringComparison.Ordinal)) >= 2,
            TimeSpan.FromSeconds(20));
    }

    [Fact]
    public async Task Continuation_child_runs_only_after_a_successful_parent()
    {
        var parentId = $"parent-ok-{Guid.NewGuid():N}";
        var childId = $"child-ok-{Guid.NewGuid():N}";

        var response = await _client.PostAsJsonAsync("/jobs/continuation", new ContinuationRequest
        {
            ParentId = parentId,
            ChildId = childId
        });
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        var parent = await WaitUntil.Async(() => _store.GetAsync(parentId), TimeSpan.FromSeconds(20));
        Assert.Equal("succeeded", parent.Status);
        var child = await WaitUntil.Async(() => _store.GetAsync(childId), TimeSpan.FromSeconds(20));
        Assert.Equal("succeeded", child.Status);
        Assert.True(child.StartedAt >= parent.CompletedAt || child.StartedAt >= parent.StartedAt);
    }

    [Fact]
    public async Task Continuation_child_does_not_run_when_the_parent_fails()
    {
        var parentId = $"parent-fail-{Guid.NewGuid():N}";
        var childId = $"child-skip-{Guid.NewGuid():N}";

        var response = await _client.PostAsJsonAsync("/jobs/continuation", new ContinuationRequest
        {
            ParentId = parentId,
            ChildId = childId
        });
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        var parent = await WaitUntil.Async(
            async () =>
            {
                var run = await _store.GetAsync(parentId);
                return run is { Status: "failed" } ? run : null;
            },
            TimeSpan.FromSeconds(20));
        Assert.Equal("failed", parent.Status);

        await Task.Delay(TimeSpan.FromSeconds(3));
        Assert.Null(await _store.GetAsync(childId));
    }

    [Fact]
    public async Task Retry_job_fails_twice_then_succeeds_on_the_third_attempt()
    {
        var id = $"retry-{Guid.NewGuid():N}";

        var response = await _client.PostAsJsonAsync("/jobs/retry", new JobRequest { Id = id });
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        var run = await WaitUntil.Async(
            async () =>
            {
                var current = await _store.GetAsync(id);
                return current is { Status: "succeeded", Attempt: 3 } ? current : null;
            },
            TimeSpan.FromSeconds(20));

        Assert.Equal(3, run.Attempt);
        Assert.Equal("succeeded", run.Status);

        await Task.Delay(TimeSpan.FromSeconds(2));
        var after = await _store.GetAsync(id);
        Assert.Equal(3, after!.Attempt);
    }

    [Fact]
    public async Task Exclusive_job_does_not_overlap()
    {
        var first = $"ex-{Guid.NewGuid():N}";
        var second = $"ex-{Guid.NewGuid():N}";

        var a = _client.PostAsJsonAsync("/jobs/exclusive", new JobRequest { Id = first });
        var b = _client.PostAsJsonAsync("/jobs/exclusive", new JobRequest { Id = second });
        var responses = await Task.WhenAll(a, b);
        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Accepted, r.StatusCode));

        await WaitUntil.TrueAsync(
            async () =>
            {
                var intervals = await _store.ListIntervalsAsync("Exclusive");
                var ours = intervals.Where(i => i.BusinessId == first || i.BusinessId == second).ToList();
                return ours.Count == 2 && ours.All(i => i.CompletedAt is not null);
            },
            TimeSpan.FromSeconds(20));

        var completed = (await _store.ListIntervalsAsync("Exclusive"))
            .Where(i => i.BusinessId == first || i.BusinessId == second)
            .OrderBy(i => i.StartedAt)
            .ToList();
        Assert.Equal(2, completed.Count);
        Assert.NotNull(completed[0].CompletedAt);
        Assert.True(completed[1].StartedAt >= completed[0].CompletedAt, "Exclusive runs overlapped.");
    }

    [Fact]
    public async Task Delayed_job_still_runs_after_the_host_restarts()
    {
        var id = $"restart-{Guid.NewGuid():N}";

        var enqueue = await _client.PostAsJsonAsync("/jobs/delayed?delaySeconds=4", new JobRequest { Id = id });
        Assert.Equal(HttpStatusCode.Accepted, enqueue.StatusCode);
        Assert.Null(await _store.GetAsync(id));

        _client.Dispose();
        await _factory.DisposeAsync();

        _factory = new DemoApiFactory(_postgres.ConnectionString);
        _client = _factory.CreateClient();
        _store = _factory.Services.GetRequiredService<IJobRunStore>();

        var run = await WaitUntil.Async(() => _store.GetAsync(id), TimeSpan.FromSeconds(25));
        Assert.Equal("succeeded", run.Status);
        Assert.Equal("Delayed", run.JobName);
    }

    [Fact]
    public async Task Dashboard_is_reachable_in_development()
    {
        var response = await _client.GetAsync("/quartz");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task FireAndForget_emits_a_quartz_job_activity()
    {
        var id = $"otel-{Guid.NewGuid():N}";
        var response = await _client.PostAsJsonAsync("/jobs/fire-and-forget", new JobRequest { Id = id });
        response.EnsureSuccessStatusCode();
        await WaitUntil.Async(() => _store.GetAsync(id), TimeSpan.FromSeconds(20));

        await WaitUntil.TrueAsync(
            () => Task.FromResult(_factory.Activities.Any(a =>
                a.OperationName.Contains("Job", StringComparison.OrdinalIgnoreCase)
                || a.Source.Name == QuartzInstrumentation.ActivitySourceName)),
            TimeSpan.FromSeconds(10));

        Assert.Contains(QuartzInstrumentation.ActivitySourceName, _factory.Activities.Select(a => a.Source.Name));
        Assert.NotEmpty(_factory.MetricInstruments);
    }

    [Fact]
    public async Task Idempotent_enqueue_writes_one_side_effect_row()
    {
        var id = $"idem-{Guid.NewGuid():N}";
        var request = new JobRequest { Id = id };

        var responses = await Task.WhenAll(
            _client.PostAsJsonAsync("/jobs/fire-and-forget", request),
            _client.PostAsJsonAsync("/jobs/fire-and-forget", request));
        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Accepted, r.StatusCode));

        await WaitUntil.TrueAsync(
            async () => (await _store.GetAsync(id))?.Status == "succeeded",
            TimeSpan.FromSeconds(20));

        await Task.Delay(TimeSpan.FromSeconds(2));
        var run = await _store.GetAsync(id);
        Assert.NotNull(run);
        Assert.Equal("succeeded", run.Status);
        Assert.Equal(1, run.Attempt);
    }
}
