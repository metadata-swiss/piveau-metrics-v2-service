using Bfs.Iop.MetricsV2.Abstractions.Catalogs;
using Bfs.Iop.MetricsV2.Abstractions.Distributions.Enums;

namespace Bfs.Iop.MetricsV2.Business.Catalogs;

/// <summary>Describes a single metric for which coverage is calculated.</summary>
public sealed record MetricDescriptor(MetricDimension Dimension, string Indicator, string Property);

/// <summary>Calculates coverage = entities passing a metric / evaluated entities * 100.</summary>
public static class MetricCoverageCalculator
{
    /// <param name="metrics">Metrics in rule order.</param>
    /// <param name="passedPerEntity">For each evaluated entity, the pass flags in the same order as <paramref name="metrics"/>.</param>
    public static IReadOnlyList<MetricCoverage> Calculate(
        IReadOnlyList<MetricDescriptor> metrics,
        IReadOnlyList<IReadOnlyList<bool>> passedPerEntity)
    {
        var evaluated = passedPerEntity.Count;
        var coverage = new List<MetricCoverage>(metrics.Count);
        for (var i = 0; i < metrics.Count; i++)
        {
            var passed = passedPerEntity.Count(r => r[i]);
            var percentage = evaluated == 0 ? 0 : Math.Round(passed * 100.0 / evaluated, 2);
            var m = metrics[i];
            coverage.Add(new MetricCoverage(m.Dimension, m.Indicator, m.Property, passed, evaluated, percentage));
        }

        return coverage;
    }
}
