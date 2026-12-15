namespace Bfs.Iop.MetricsV2.Abstractions.Datasets;

/// <summary>Access to the controlled vocabularies used by the dataset metrics.</summary>
public interface IDatasetVocabularies
{
    bool IsAccessRightFromVocabulary(string accessRight);
}
