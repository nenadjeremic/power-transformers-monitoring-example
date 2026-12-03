using Ptm.Api.Import.Parsing;
using Ptm.Api.Import.Reporting;

namespace Ptm.Api.Tests.Import.Parsing;

public class ReadingParserTests
{
    private readonly ImportReport report = new();

    [Fact]
    public void Parse_InvalidReadings_AreSkippedWithReasonWhileValidOnesAreKept()
    {
        var element = Record("""
            { "timestamp": "2026-09-27T00:00:00Z", "voltage": "33000" },
            { "timestamp": "2026-09-27T01:00:00Z", "voltage": 33100.5 },
            { "timestamp": "yesterday", "voltage": 33000 },
            { "timestamp": "2026-09-27T02:00:00Z", "voltage": null },
            { "timestamp": "2026-09-27T03:00:00Z", "voltage": "" },
            { "timestamp": "2026-09-27T04:00:00Z", "voltage": "ERR" },
            { "timestamp": "2026-09-27T05:00:00Z", "voltage": true },
            { "timestamp": "2026-09-27T06:00:00Z", "voltage": -33000 },
            { "timestamp": "2026-09-27T07:00:00Z", "voltage": "NaN" },
            33000
            """);

        var readings = ReadingParser.Parse(element, report);

        Assert.Equal([33000f, 33100.5f], readings.OrderBy(r => r.Timestamp).Select(r => r.Voltage));
        Assert.Equal(new Dictionary<string, long>
        {
            [ReportReasons.InvalidTimestamp] = 1,
            [ReportReasons.VoltageNull] = 1,
            [ReportReasons.VoltageEmpty] = 1,
            [ReportReasons.VoltageNotANumber] = 1,
            [ReportReasons.VoltageUnexpectedType] = 1,
            [ReportReasons.VoltageOutOfRange] = 2, // negative, and NaN (which float.TryParse accepts)
            [ReportReasons.ReadingNotAnObject] = 1,
        }, report.Readings.Skipped);
    }

    [Theory]
    [InlineData("2026-09-27T02:00:00+02:00")] // with offset: converted to UTC
    [InlineData("2026-09-27T00:00:00")]       // without offset: taken as UTC
    public void Parse_Timestamp_IsStoredAsUtc(string timestamp)
    {
        var reading = Assert.Single(ReadingParser.Parse(Record($$"""{ "timestamp": "{{timestamp}}", "voltage": 33000 }"""), report));

        Assert.Equal(new DateTime(2026, 9, 27, 0, 0, 0, DateTimeKind.Utc), reading.Timestamp);
        Assert.Equal(DateTimeKind.Utc, reading.Timestamp.Kind);
    }

    /// <summary>A transformer record with the given readings (comma-separated JSON values).</summary>
    private static System.Text.Json.JsonElement Record(string readings) =>
        Json.Parse($$"""{ "assetId": 7, "voltageReadings": [ {{readings}} ] }""");
}
