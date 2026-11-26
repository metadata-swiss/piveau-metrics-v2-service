namespace Bfs.Iop.MetricsV2.Business.Distributions.Rules;

public sealed record DistributionRuleOutcome(bool Passed, string? Detail)
{
    public static DistributionRuleOutcome Pass() => new(true, null);

    public static DistributionRuleOutcome Fail(string detail) => new(false, detail);
}
