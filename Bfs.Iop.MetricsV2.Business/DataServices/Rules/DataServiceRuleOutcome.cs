namespace Bfs.Iop.MetricsV2.Business.DataServices.Rules;

public sealed record DataServiceRuleOutcome(bool Passed, string? Detail)
{
    public static DataServiceRuleOutcome Pass() => new(true, null);

    public static DataServiceRuleOutcome Fail(string detail) => new(false, detail);
}
