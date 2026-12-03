using Ptm.Api.Import.Parsing;
using Ptm.Api.Import.Reporting;
using Ptm.Api.Models;

namespace Ptm.Api.Tests.Import.Parsing;

public class TransformerParserTests
{
    private readonly ImportCounts counts = new();

    [Theory]
    [InlineData("42", ReportReasons.NotAnObject)]
    [InlineData("""{ "assetId": "7", "name": "T1", "health": "Good" }""", ReportReasons.InvalidAssetId)]
    [InlineData("""{ "assetId": 7, "name": "   ", "health": "Good" }""", ReportReasons.MissingName)]
    [InlineData("""{ "assetId": 7, "name": "T1", "health": "2" }""", ReportReasons.InvalidHealth)] // Enum.TryParse would accept it
    public void Parse_InvalidRecord_IsSkippedWithReason(string json, string reason)
    {
        var transformer = TransformerParser.Parse(Json.Parse(json), counts);

        Assert.Null(transformer);
        Assert.Equal(new Dictionary<string, long> { [reason] = 1 }, counts.Skipped);
    }

    [Fact]
    public void Parse_UntidyFields_AreCleanedAndReportedAsFixed()
    {
        var element = Json.Parse("""{ "assetId": 7, "name": "  Ashbury T1 ", "region": " Glasgow ", "health": " critical " }""");

        var transformer = TransformerParser.Parse(element, counts);

        Assert.NotNull(transformer);
        Assert.Equal(("Ashbury T1", "Glasgow", TransformerHealth.Critical), (transformer.Name, transformer.Region, transformer.Health));
        Assert.Equal(new Dictionary<string, long>
        {
            [ReportReasons.NameTrimmed] = 1,
            [ReportReasons.RegionTrimmed] = 1,
            [ReportReasons.HealthNormalized] = 1,
        }, counts.Fixed);
    }

    [Fact]
    public void Parse_MissingRegion_KeepsTransformerWithUnknownRegion()
    {
        var transformer = TransformerParser.Parse(Json.Parse("""{ "assetId": 7, "name": "T1", "health": "Good" }"""), counts);

        Assert.NotNull(transformer);
        Assert.Null(transformer.Region);
        Assert.Equal(1, counts.Notes[ReportReasons.RegionMissing]);
    }
}
