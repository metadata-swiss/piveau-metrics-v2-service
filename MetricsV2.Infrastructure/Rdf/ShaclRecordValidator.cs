using MetricsV2.Core.Interfaces;
using MetricsV2.Core.Models;
using MetricsV2.Core.Validation;
using VDS.RDF;

namespace MetricsV2.Infrastructure.Rdf;

/// <summary>
/// Maps records to an RDF data graph and validates it against the loaded SHACL shapes graph.
/// Every named property shape yields one pass/fail finding per record.
/// </summary>
public sealed class ShaclRecordValidator(ShaclRuleSetProvider provider, CsvToRdfMapper mapper) : IRecordValidator
{
    public Task<IReadOnlyList<RecordValidationResult>> ValidateAsync(IReadOnlyList<DatasetRecord> records, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ruleSet = provider.GetLoadedRuleSet();
        if (!ruleSet.Info.IsValid || ruleSet.Shapes is null)
            throw new RuleSetUnavailableException("The SHACL rule set is not loaded: " + string.Join("; ", ruleSet.Info.Errors));

        var mapped = mapper.Map(records);

        VDS.RDF.Shacl.Validation.Report report;
        // ShapesGraph is shared; serialize access because its thread-safety is not documented.
        lock (ruleSet.SyncRoot)
        {
            report = ruleSet.Shapes.Validate(mapped.Graph);
        }
        cancellationToken.ThrowIfCancellationRequested();

        var byFocus = report.Results.ToLookup(r => r.FocusNode);
        var output = new List<RecordValidationResult>(records.Count);
        foreach (var record in records)
        {
            var subject = mapped.SubjectsByRow[record.RowNumber];
            var results = byFocus[subject].ToList();
            var findings = new List<ValidationFinding>();

            foreach (var rule in ruleSet.Rules)
            {
                var violations = results.Where(r => r.SourceShape.Equals(rule.ShapeNode)).ToList();
                findings.Add(violations.Count == 0
                    ? new ValidationFinding(rule.RuleId, rule.Property, true, rule.PassMessage, "info")
                    : new ValidationFinding(rule.RuleId, rule.Property, false,
                        violations[0].Message?.Value ?? rule.FailureMessage, Severity(violations[0].Severity)));
            }

            // Violations from shapes that are not named property shapes (e.g. node-level constraints).
            foreach (var r in results.Where(r => !ruleSet.Rules.Any(rule => r.SourceShape.Equals(rule.ShapeNode))))
            {
                var id = r.SourceShape is IUriNode u ? ShaclRuleSetLoader.LocalName(u.Uri) : "shacl-constraint";
                findings.Add(new ValidationFinding(id, "(record)", false, r.Message?.Value ?? "SHACL constraint violated.", Severity(r.Severity)));
            }

            output.Add(new RecordValidationResult(record.RowNumber, record.DatasetId, findings));
        }

        return Task.FromResult<IReadOnlyList<RecordValidationResult>>(output);
    }

    private static string Severity(INode? node) => node is IUriNode u ? ShaclRuleSetLoader.LocalName(u.Uri).ToLowerInvariant() : "violation";
}
