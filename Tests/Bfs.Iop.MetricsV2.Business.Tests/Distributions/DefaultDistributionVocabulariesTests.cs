using AwesomeAssertions;
using AwesomeAssertions.Execution;
using Bfs.Iop.MetricsV2.Business.Distributions;
using Bfs.Iop.MetricsV2.Business.Tests.Helpers;

namespace Bfs.Iop.MetricsV2.Business.Tests.Distributions;

[TestFixture(TestOf = typeof(DefaultDistributionVocabulary))]
internal sealed class DefaultDistributionVocabulariesTests
{
    private readonly DefaultDistributionVocabulary _subject = TestVocabulary.Create();

    [TestCase("http")]
    [TestCase("https")]
    public async Task Given_eu_csv_file_type_When_FindFileType_Then_entry_is_open_and_machine_readable(string scheme)
    {
        // Act
        var result = await _subject.TryFindFileTypeAsync($"{scheme}://publications.europa.eu/resource/authority/file-type/CSV", CancellationToken.None);

        // Assert
        using var _ = new AssertionScope();
        result.Should().NotBeNull();
        result!.Code.Should().Be("CSV");
        result.NonProprietary.Should().BeTrue();
        result.MachineReadable.Should().BeTrue();
    }

    [Test]
    public async Task Given_proprietary_file_type_When_FindFileType_Then_entry_is_proprietary()
    {
        // Act
        var result = await _subject.TryFindFileTypeAsync("http://publications.europa.eu/resource/authority/file-type/XLS", CancellationToken.None);

        // Assert
        result!.NonProprietary.Should().BeFalse();
        result.MachineReadable.Should().BeTrue();
    }

    [TestCase("CSV")]
    [TestCase("text/csv")]
    [TestCase("https://example.org/file-type/CSV")]
    [TestCase("https://publications.europa.eu/resource/authority/file-type/UNKNOWN")]
    [TestCase("https://publications.europa.eu.example.org/resource/authority/file-type/CSV")]
    [TestCase("ftp://publications.europa.eu/resource/authority/file-type/CSV")]
    [TestCase("http://publications.europa.eu/resource/authority/file-type/UNKNOWN")]
    public async Task Given_value_outside_vocabulary_When_FindFileType_Then_null_is_returned(string format)
    {
        // Act
        var result = await _subject.TryFindFileTypeAsync(format, CancellationToken.None);

        // Assert
        result.Should().BeNull();
    }

    [TestCase("http://dcat-ap.ch/vocabulary/licenses/terms_open", true)]
    [TestCase("http://dcat-ap.ch/vocabulary/licenses/terms_by", true)]
    [TestCase("http://dcat-ap.ch/vocabulary/licenses/terms_ask", true)]
    [TestCase("http://dcat-ap.ch/vocabulary/licenses/terms_by_ask", true)]
    [TestCase("https://creativecommons.org/publicdomain/zero/1.0/", true)]
    [TestCase("https://creativecommons.org/licenses/by/4.0/", true)]
    [TestCase("https://creativecommons.org/licenses/by-sa/4.0/", true)]
    [TestCase("http://dcat-ap.ch/vocabulary/licenses/", false)]
    [TestCase("http://dcat-ap.ch/vocabulary/licenses/terms_unknown", false)]
    [TestCase("http://dcat-ap.ch/vocabulary/licenses/terms_by?x=1", false)]
    [TestCase("http://dcat-ap.ch/vocabulary/licenses/TERMS_BY", false)]
    [TestCase("https://dcat-ap.ch/vocabulary/licenses/terms_by", false)]
    [TestCase("https://creativecommons.org/licenses/by/3.0/", false)]
    [TestCase("http://publications.europa.eu/resource/authority/licence/CC_BY_4_0", false)]
    [TestCase("https://publications.europa.eu/resource/authority/licence/CC_BY_4_0", false)]
    public void Given_licence_When_IsLicenceFromVocabulary_Then_result_is_expected(string licence, bool expected)
    {
        // Act
        var result = _subject.IsLicenceFromVocabulary(licence);

        // Assert
        result.Should().Be(expected);
    }

    [TestCase("text/csv", true)]
    [TestCase("application/json; charset=utf-8", true)]
    [TestCase("http://www.iana.org/assignments/media-types/text/csv", true)]
    [TestCase("https://www.iana.org/assignments/media-types/application/pdf", true)]
    [TestCase("application/x-unknown", false)]
    [TestCase("csv", false)]
    public async Task Given_media_type_When_IsIanaMediaType_Then_result_is_expected(string mediaType, bool expected)
    {
        // Act
        var result = await _subject.IsIanaMediaTypeAsync(mediaType, CancellationToken.None);

        // Assert
        result.Should().Be(expected);
    }
}
