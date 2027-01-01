using System.Diagnostics.Metrics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using ShuffleSeries.Shared.Core.Web.Observability;

namespace ShuffleSeries.Shared.Core.Tests.Web.Observability;

public class OpenTelemetryExtensionsTests
{
    [Fact]
    public void AddSharedOpenTelemetry_ShouldExportTheMetersOfTheServices()
    {
        var exporter = new NameCollectingExporter();
        var services = new ServiceCollection();
        services.AddSharedOpenTelemetry(new ConfigurationBuilder().Build(), "Test.Api");
        services.ConfigureOpenTelemetryMeterProvider(metrics => metrics.AddReader(new BaseExportingMetricReader(exporter)));
        using var provider = services.BuildServiceProvider();
        var meterProvider = provider.GetRequiredService<MeterProvider>();
        using var own = new Meter("ShuffleSeries.Test");
        using var foreign = new Meter("SomeLibrary");

        own.CreateCounter<long>("own.counter").Add(1);
        foreign.CreateCounter<long>("foreign.counter").Add(1);
        meterProvider.ForceFlush();

        exporter.Names.Should().Contain("own.counter").And.NotContain("foreign.counter");
    }

    private sealed class NameCollectingExporter : BaseExporter<Metric>
    {
        public List<string> Names { get; } = [];

        public override ExportResult Export(in Batch<Metric> batch)
        {
            foreach (var metric in batch)
            {
                Names.Add(metric.Name);
            }

            return ExportResult.Success;
        }
    }
}
