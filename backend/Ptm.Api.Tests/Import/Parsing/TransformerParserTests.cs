using Ptm.Api.Import.Parsing;
using Ptm.Api.Import.Reporting;
using Ptm.Api.Models;

namespace Ptm.Api.Tests.Import.Parsing;

public class TransformerParserTests
{
    private readonly ImportCounts counts = new();

    [Fact]
    public void Parse_ValidRecord_ReturnsTransformerWithoutFixesOrNotes()
    {
        var element = Json.Parse("""{ "assetId": 7, "name": "Ashbury Primary T1", "region": "Glasgow", "health": "Good" }""");

        var transformer = TransformerParser.Parse(element, counts);

        Assert.NotNull(transformer);
        Assert.Equal(7, transformer.AssetId);
        Assert.Equal("Ashbury Primary T1", transformer.Name);
        Assert.Equal("Glasgow", transformer.Region);
        Assert.Equal(TransformerHealth.Good, transformer.Health);
        Assert.Empty(counts.Skipped);
        Assert.Empty(counts.Fixed);
        Assert.Empty(counts.Notes);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("42")]
    [InlineData("null")]
    public void Parse_NotAnObject_IsSkipped(string json)
    {
        AssertSkipped(json, ReportReasons.NotAnObject);
    }

    [Theory]
    [InlineData("""{ "name": "T1", "health": "Good" }""")]                      // missing
    [InlineData("""{ "assetId": "7", "name": "T1", "health": "Good" }""")]      // string, not a number
    [InlineData("""{ "assetId": 0, "name": "T1", "health": "Good" }""")]        // not positive
    [InlineData("""{ "assetId": -3, "name": "T1", "health": "Good" }""")]
    [InlineData("""{ "assetId": 1.5, "name": "T1", "health": "Good" }""")]      // not an integer
    [InlineData("""{ "assetId": 3000000000, "name": "T1", "health": "Good" }""")] // larger than int
    public void Parse_InvalidAssetId_IsSkipped(string json)
    {
        AssertSkipped(json, ReportReasons.InvalidAssetId);
    }

    [Theory]
    [InlineData("""{ "assetId": 7, "health": "Good" }""")]
    [InlineData("""{ "assetId": 7, "name": null, "health": "Good" }""")]
    [InlineData("""{ "assetId": 7, "name": "", "health": "Good" }""")]
    [InlineData("""{ "assetId": 7, "name": "   ", "health": "Good" }""")]
    [InlineData("""{ "assetId": 7, "name": 12, "health": "Good" }""")]
    public void Parse_MissingName_IsSkipped(string json)
    {
        AssertSkipped(json, ReportReasons.MissingName);
    }

    [Theory]
    [InlineData("""{ "assetId": 7, "name": "T1" }""")]
    [InlineData("""{ "assetId": 7, "name": "T1", "health": null }""")]
    [InlineData("""{ "assetId": 7, "name": "T1", "health": "" }""")]
    [InlineData("""{ "assetId": 7, "name": "T1", "health": "Unknown" }""")]
    [InlineData("""{ "assetId": 7, "name": "T1", "health": "2" }""")]   // Enum.TryParse would accept numbers
    [InlineData("""{ "assetId": 7, "name": "T1", "health": 2 }""")]
    public void Parse_MissingOrUnknownHealth_IsSkipped(string json)
    {
        AssertSkipped(json, ReportReasons.InvalidHealth);
    }

    [Theory]
    [InlineData("good", TransformerHealth.Good)]
    [InlineData("CRITICAL", TransformerHealth.Critical)]
    [InlineData(" Fair ", TransformerHealth.Fair)]
    public void Parse_HealthWithOtherCaseOrWhitespace_IsNormalizedAndReported(string health, TransformerHealth expected)
    {
        var element = Json.Parse($$"""{ "assetId": 7, "name": "T1", "health": "{{health}}" }""");

        var transformer = TransformerParser.Parse(element, counts);

        Assert.Equal(expected, transformer?.Health);
        Assert.Equal(1, counts.Fixed[ReportReasons.HealthNormalized]);
    }

    [Fact]
    public void Parse_NameWithSurroundingWhitespace_IsTrimmedAndReported()
    {
        var element = Json.Parse("""{ "assetId": 7, "name": "  Ashbury T1 ", "health": "Good" }""");

        var transformer = TransformerParser.Parse(element, counts);

        Assert.Equal("Ashbury T1", transformer?.Name);
        Assert.Equal(1, counts.Fixed[ReportReasons.NameTrimmed]);
    }

    [Fact]
    public void Parse_RegionWithSurroundingWhitespace_IsTrimmedAndReported()
    {
        var element = Json.Parse("""{ "assetId": 7, "name": "T1", "region": " Glasgow  ", "health": "Good" }""");

        var transformer = TransformerParser.Parse(element, counts);

        Assert.Equal("Glasgow", transformer?.Region);
        Assert.Equal(1, counts.Fixed[ReportReasons.RegionTrimmed]);
    }

    [Theory]
    [InlineData("""{ "assetId": 7, "name": "T1", "health": "Good" }""")]
    [InlineData("""{ "assetId": 7, "name": "T1", "region": null, "health": "Good" }""")]
    [InlineData("""{ "assetId": 7, "name": "T1", "region": " ", "health": "Good" }""")]
    public void Parse_MissingRegion_IsKeptAsNullWithNote(string json)
    {
        var transformer = TransformerParser.Parse(Json.Parse(json), counts);

        Assert.NotNull(transformer);
        Assert.Null(transformer.Region);
        Assert.Equal(1, counts.Notes[ReportReasons.RegionMissing]);
        Assert.Empty(counts.Skipped);
    }

    private void AssertSkipped(string json, string reason)
    {
        var transformer = TransformerParser.Parse(Json.Parse(json), counts);

        Assert.Null(transformer);
        Assert.Equal(new Dictionary<string, int> { [reason] = 1 }, counts.Skipped);
    }
}
