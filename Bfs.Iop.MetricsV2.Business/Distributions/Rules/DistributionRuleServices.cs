using Bfs.Iop.MetricsV2.Abstractions.Distributions;

namespace Bfs.Iop.MetricsV2.Business.Distributions.Rules;

public sealed record DistributionRuleServices(
    IUrlAccessibilityChecker AccessibilityChecker,
    IDistributionVocabulary Vocabularies);
