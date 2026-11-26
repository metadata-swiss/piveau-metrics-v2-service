using AwesomeAssertions;
using AwesomeAssertions.Execution;
using Bfs.Iop.MetricsV2.Business.Distributions;

namespace Bfs.Iop.MetricsV2.Business.Tests.Distributions;

[TestFixture(TestOf = typeof(DefaultDistributionVocabularies))]
internal sealed class DefaultDistributionVocabulariesTests
{
    private readonly DefaultDistributionVocabularies _subject = new();

    [Test]
    public void Given_eu_csv_file_type_When_FindFileType_Then_entry_is_open_and_machine_readable()
    {
        // Act
        var result = _subject.TryFindFileType("http://publications.europa.eu/resource/authority/file-type/CSV");

        // Assert
        using var _ = new AssertionScope();
        result.Should().NotBeNull();
        result!.Code.Should().Be("CSV");
        result.NonProprietary.Should().BeTrue();
        result.MachineReadable.Should().BeTrue();
    }

    [Test]
    public void Given_proprietary_file_type_When_FindFileType_Then_entry_is_proprietary()
    {
        // Act
        var result = _subject.TryFindFileType("http://publications.europa.eu/resource/authority/file-type/XLS");

        // Assert
        result!.NonProprietary.Should().BeFalse();
    }

    [TestCase("CSV")]
    [TestCase("text/csv")]
    [TestCase("https://example.org/file-type/CSV")]
    [TestCase("http://publications.europa.eu/resource/authority/file-type/UNKNOWN")]
    public void Given_value_outside_vocabulary_When_FindFileType_Then_null_is_returned(string format)
    {
        // Act
        var result = _subject.TryFindFileType(format);

        // Assert
        result.Should().BeNull();
    }

    [TestCase("http://publications.europa.eu/resource/authority/licence/CC_BY_4_0", true)]
    [TestCase("http://publications.europa.eu/resource/authority/licence/", false)]
    [TestCase("https://creativecommons.org/licenses/by/4.0/", false)]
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
    public void Given_media_type_When_IsIanaMediaType_Then_result_is_expected(string mediaType, bool expected)
    {
        // Act
        var result = _subject.IsIanaMediaType(mediaType);

        // Assert
        result.Should().Be(expected);
    }
}
