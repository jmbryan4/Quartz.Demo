using Npgsql;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Quartz;
using Quartz.Diagnostics;
using Quartz.Demo.App;
using Quartz.Demo.Jobs;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Scheduler")
    ?? throw new InvalidOperationException("Connection string 'Scheduler' is not configured.");

builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));
builder.Services.AddSingleton<IJobRunStore, JobRunStore>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.Scan(scan => scan
    .FromAssemblyOf<FireAndForgetJob>()
    .AddClasses(classes => classes.Where(type => type.Name.EndsWith("Job", StringComparison.Ordinal)))
    .AsSelf()
    .WithTransientLifetime());

builder.Services.AddQuartz(q =>
{
    q.UsePersistentStore(store =>
    {
        store.UsePostgres(connectionString);
        store.UseSystemTextJsonSerializer();
        store.ProvisionSchema();
    });
    q.AddJob<ExclusiveJob>(job => job.WithIdentity(JobEndpoints.ExclusiveJobName).StoreDurably());
});
builder.Services.AddQuartzHostedService(options => options.WaitForJobsToComplete = true);
builder.Services.AddQuartzDashboard();


builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService("Quartz.Demo"))
    .WithTracing(tracing =>
    {
        tracing.AddSource(QuartzInstrumentation.ActivitySourceName);
        tracing.AddAspNetCoreInstrumentation();
        if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
        {
            tracing.AddOtlpExporter();
        }
    })
    .WithMetrics(metrics =>
    {
        metrics.AddMeter(QuartzInstrumentation.MeterName);
        if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
        {
            metrics.AddOtlpExporter();
        }
    });

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<IJobRunStore>().EnsureSchemaAsync();
}

app.UseAntiforgery();
app.MapStaticAssets();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapJobEndpoints();

var dashboard = app.MapQuartzDashboard("/quartz");
if (app.Environment.IsDevelopment())
{
    dashboard.AllowAnonymous();
}
else
{
    dashboard.RequireAuthorization();
}

app.Run();

public partial class Program;
