namespace Bfs.Iop.MetricsV2.Abstractions.Distributions;

/// <summary>Access to the controlled vocabularies used by the distribution metrics.</summary>
public interface IDistributionVocabulary
{
    Task<FileTypeEntry?> TryFindFileTypeAsync(string format, CancellationToken cancellationToken);
    bool IsLicenceFromVocabulary(string licence);
    Task<bool> IsIanaMediaTypeAsync(string mediaType, CancellationToken cancellationToken);
}
