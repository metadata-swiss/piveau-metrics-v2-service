using Bfs.Iop.MetricsV2.Abstractions.Datasets;

namespace Bfs.Iop.MetricsV2.Business.Datasets;

/// <summary>Built-in snapshot of the vocabularies; replace it to load the full vocabularies.</summary>
public sealed class DefaultDatasetVocabularies : IDatasetVocabularies
{
    public const string AccessRightBase = "http://publications.europa.eu/resource/authority/access-right/";

    // Snapshot of the EU access-right vocabulary.
    private static readonly HashSet<string> AccessRights = new(StringComparer.OrdinalIgnoreCase)
    {
        "PUBLIC", "RESTRICTED", "NON_PUBLIC", "CONFIDENTIAL", "SENSITIVE", "NORMAL", "OP_DATPRO"
    };

    public bool IsAccessRightFromVocabulary(string accessRight)
    {
        if (!accessRight.StartsWith(AccessRightBase, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return AccessRights.Contains(accessRight[AccessRightBase.Length..].Trim('/'));
    }
}
