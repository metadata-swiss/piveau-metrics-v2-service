namespace Bfs.Iop.MetricsV2.Abstractions.Distributions;

/// <summary>Access to the controlled vocabularies used by the distribution metrics.</summary>
public interface IDistributionVocabularies
{
    FileTypeEntry? TryFindFileType(string format);
    bool IsLicenceFromVocabulary(string licence);
    bool IsIanaMediaType(string mediaType);
}
