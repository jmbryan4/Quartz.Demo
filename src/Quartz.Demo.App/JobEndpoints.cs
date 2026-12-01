using Microsoft.AspNetCore.Mvc;
using Quartz;
using Quartz.Demo.Jobs;

namespace Quartz.Demo.App;

public static class JobEndpoints
{
    public const string ExclusiveJobName = "exclusive";
    public const string RecurringJobGroup = "recurring";

    public static void MapJobEndpoints(this WebApplication app)
    {
        var jobs = app.MapGroup("/jobs");

        jobs.MapPost("/fire-and-forget", async (JobRequest request, ISchedulerFactory schedulers, CancellationToken cancellationToken) =>
        {
            var scheduler = await schedulers.GetScheduler(cancellationToken);
            var scheduled = await scheduler.ScheduleJob<FireAndForgetJob, JobRequest>(
                request,
                TimeSpan.Zero,
                cancellationToken: cancellationToken);
            return Results.Accepted(value: new { request.Id, trigger = scheduled.TriggerKey.ToString() });
        });

        jobs.MapPost("/delayed", async (JobRequest request, [FromQuery] int delaySeconds, ISchedulerFactory schedulers, CancellationToken cancellationToken) =>
        {
            if (delaySeconds < 0)
            {
                return Results.BadRequest("delaySeconds must be zero or greater.");
            }

            var scheduler = await schedulers.GetScheduler(cancellationToken);
            var scheduled = await scheduler.ScheduleJob<DelayedJob, JobRequest>(
                request,
                TimeSpan.FromSeconds(delaySeconds),
                cancellationToken: cancellationToken);
            return Results.Accepted(value: new { request.Id, trigger = scheduled.TriggerKey.ToString() });
        });

        jobs.MapPut("/recurring", async (RecurringRequest request, ISchedulerFactory schedulers, CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Name))
            {
                return Results.BadRequest("Name is required.");
            }

            var scheduler = await schedulers.GetScheduler(cancellationToken);
            var jobKey = new JobKey(request.Name, RecurringJobGroup);
            var triggerKey = new TriggerKey(request.Name, RecurringJobGroup);

            await scheduler.DeleteJob(jobKey, cancellationToken);
            var job = JobBuilder.Create<HeartbeatJob>()
                .WithIdentity(jobKey)
                .StoreDurably()
                .Build();

            var interval = request.IntervalSeconds is > 0 and < 60
                ? TimeSpan.FromSeconds(request.IntervalSeconds.Value)
                : TimeSpan.FromSeconds(2);

            ITrigger trigger;
            if (!string.IsNullOrWhiteSpace(request.Cron))
            {
                trigger = TriggerBuilder.Create()
                    .WithIdentity(triggerKey)
                    .ForJob(jobKey)
                    .WithCronSchedule(request.Cron)
                    .Build();
            }
            else
            {
                trigger = TriggerBuilder.Create()
                    .WithIdentity(triggerKey)
                    .ForJob(jobKey)
                    .WithSimpleSchedule(s => s.WithInterval(interval).RepeatForever())
                    .Build();
            }

            await scheduler.ScheduleJob(job, trigger, new ScheduleJobOptions { Replace = true }, cancellationToken);
            return Results.Ok(new { request.Name, request.Cron, intervalSeconds = interval.TotalSeconds });
        });

        jobs.MapPost("/retry", async (JobRequest request, ISchedulerFactory schedulers, CancellationToken cancellationToken) =>
        {
            var scheduler = await schedulers.GetScheduler(cancellationToken);
            var scheduled = await scheduler.ScheduleJob<RetryJob, JobRequest>(
                request,
                TimeSpan.Zero,
                cancellationToken: cancellationToken);
            return Results.Accepted(value: new { request.Id, trigger = scheduled.TriggerKey.ToString() });
        });

        jobs.MapPost("/exclusive", async (JobRequest request, ISchedulerFactory schedulers, CancellationToken cancellationToken) =>
        {
            var scheduler = await schedulers.GetScheduler(cancellationToken);
            var jobKey = new JobKey(ExclusiveJobName);
            if (await scheduler.GetJobDetail(jobKey, cancellationToken) is null)
            {
                var job = JobBuilder.Create<ExclusiveJob>()
                    .WithIdentity(jobKey)
                    .StoreDurably()
                    .Build();
                await scheduler.AddJob(job, new AddJobOptions { Replace = true }, cancellationToken);
            }

            var trigger = TriggerBuilder.Create()
                .ForJob(jobKey)
                .StartNow()
                .UsingJobData("id", request.Id)
                .Build();
            await scheduler.ScheduleJob(trigger, new ScheduleJobOptions(), cancellationToken);
            return Results.Accepted(value: new { request.Id });
        });

        jobs.MapPost("/continuation", async (ContinuationRequest request, ISchedulerFactory schedulers, CancellationToken cancellationToken) =>
        {
            var scheduler = await schedulers.GetScheduler(cancellationToken);
            // Delay the parent slightly so the child continuation can be stored
            // before the one-shot parent is deleted on completion.
            var parent = await scheduler.ScheduleJob<ContinuationParentJob, JobRequest>(
                new JobRequest { Id = request.ParentId },
                TimeSpan.FromSeconds(1),
                cancellationToken: cancellationToken);
            var child = await scheduler.ScheduleJob<ContinuationChildJob, JobRequest>(
                new JobRequest { Id = request.ChildId },
                Continuation.After(parent.TriggerKey),
                cancellationToken: cancellationToken);
            return Results.Accepted(value: new
            {
                parent = parent.TriggerKey.ToString(),
                child = child.TriggerKey.ToString()
            });
        });
    }
}

public sealed class RecurringRequest
{
    public required string Name { get; init; }
    public string? Cron { get; init; }
    public int? IntervalSeconds { get; init; }
}

public sealed class ContinuationRequest
{
    public required string ParentId { get; init; }
    public required string ChildId { get; init; }
}
