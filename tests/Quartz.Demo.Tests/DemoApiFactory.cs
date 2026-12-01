using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry.Metrics;
using Quartz.Diagnostics;

namespace Quartz.Demo.Tests;

public sealed class DemoApiFactory : WebApplicationFactory<Program>
{
    private readonly string _connectionString;
    private readonly ActivityListener _listener;

    public ConcurrentBag<Activity> Activities { get; } = [];
    public ConcurrentBag<string> MetricInstruments { get; } = [];

    public DemoApiFactory(string connectionString)
    {
        _connectionString = connectionString;
        _listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == QuartzInstrumentation.ActivitySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity => Activities.Add(activity)
        };
        ActivitySource.AddActivityListener(_listener);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Scheduler", _connectionString);
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Scheduler"] = _connectionString
            });
        });
        builder.ConfigureServices(services =>
        {
            services.ConfigureOpenTelemetryMeterProvider(metrics =>
            {
                metrics.AddMeter(QuartzInstrumentation.MeterName);
                var meterListener = new MeterListener
                {
                    InstrumentPublished = (instrument, listener) =>
                    {
                        if (instrument.Meter.Name == QuartzInstrumentation.MeterName)
                        {
                            MetricInstruments.Add(instrument.Name);
                            listener.EnableMeasurementEvents(instrument);
                        }
                    }
                };
                meterListener.Start();
                services.AddSingleton(meterListener);
            });
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureHostConfiguration(config =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Scheduler"] = _connectionString
            });
        });
        return base.CreateHost(builder);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _listener.Dispose();
        }

        base.Dispose(disposing);
    }
}
