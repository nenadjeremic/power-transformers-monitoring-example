using Ptm.Api.Import.Parsing;
using Ptm.Api.Import.Reporting;

namespace Ptm.Api.Tests.Import.Parsing;

public class ReadingParserTests
{
    private readonly ImportReport report = new();

    [Fact]
    public void Parse_ValidReadings_ReturnsThemAsUtc()
    {
        var element = Record("""
            { "timestamp": "2026-09-27T00:00:00Z", "voltage": 33012.5 },
            { "timestamp": "2026-09-27T01:00:00Z", "voltage": 32980 }
            """);

        var readings = ReadingParser.Parse(element, report);

        Assert.Equal(2, readings.Count);
        Assert.Contains(readings, r => r.Timestamp == Utc(2026, 9, 27, 0) && r.Voltage == 33012.5f);
        Assert.Contains(readings, r => r.Timestamp == Utc(2026, 9, 27, 1) && r.Voltage == 32980f);
        Assert.All(readings, r => Assert.Equal(DateTimeKind.Utc, r.Timestamp.Kind));
        Assert.Empty(report.Readings.Skipped);
    }

    [Theory]
    [InlineData("2026-09-27T02:00:00+02:00")]   // with offset: converted to UTC
    [InlineData("2026-09-27T00:00:00")]         // without offset: taken as UTC
    [InlineData("2026-09-27T00:00:00.000Z")]
    public void Parse_Timestamp_IsStoredAsUtc(string timestamp)
    {
        var element = Record($$"""{ "timestamp": "{{timestamp}}", "voltage": 33000 }""");

        var reading = Assert.Single(ReadingParser.Parse(element, report));

        Assert.Equal(Utc(2026, 9, 27, 0), reading.Timestamp);
        Assert.Equal(DateTimeKind.Utc, reading.Timestamp.Kind);
    }

    [Theory]
    [InlineData("33000.5", 33000.5f)]
    [InlineData(" 33000 ", 33000f)]
    public void Parse_VoltageAsNumericString_IsAccepted(string voltage, float expected)
    {
        var element = Record($$"""{ "timestamp": "2026-09-27T00:00:00Z", "voltage": "{{voltage}}" }""");

        var reading = Assert.Single(ReadingParser.Parse(element, report));

        Assert.Equal(expected, reading.Voltage);
    }

    [Theory]
    [InlineData("""{ "voltage": 33000 }""")]
    [InlineData("""{ "timestamp": null, "voltage": 33000 }""")]
    [InlineData("""{ "timestamp": "yesterday", "voltage": 33000 }""")]
    [InlineData("""{ "timestamp": 1790467200, "voltage": 33000 }""")]
    public void Parse_MissingOrInvalidTimestamp_IsSkipped(string reading)
    {
        AssertSkipped(reading, ReportReasons.InvalidTimestamp);
    }

    [Theory]
    [InlineData("""{ "timestamp": "2026-09-27T00:00:00Z" }""", ReportReasons.VoltageNull)]
    [InlineData("""{ "timestamp": "2026-09-27T00:00:00Z", "voltage": null }""", ReportReasons.VoltageNull)]
    [InlineData("""{ "timestamp": "2026-09-27T00:00:00Z", "voltage": "" }""", ReportReasons.VoltageEmpty)]
    [InlineData("""{ "timestamp": "2026-09-27T00:00:00Z", "voltage": "  " }""", ReportReasons.VoltageEmpty)]
    [InlineData("""{ "timestamp": "2026-09-27T00:00:00Z", "voltage": "N/A" }""", ReportReasons.VoltageNotANumber)]
    [InlineData("""{ "timestamp": "2026-09-27T00:00:00Z", "voltage": "ERR" }""", ReportReasons.VoltageNotANumber)]
    [InlineData("""{ "timestamp": "2026-09-27T00:00:00Z", "voltage": true }""", ReportReasons.VoltageUnexpectedType)]
    [InlineData("""{ "timestamp": "2026-09-27T00:00:00Z", "voltage": [33000] }""", ReportReasons.VoltageUnexpectedType)]
    public void Parse_InvalidVoltage_IsSkippedWithReason(string reading, string reason)
    {
        AssertSkipped(reading, reason);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-33000")]
    [InlineData("100000")]
    [InlineData("1e40")]          // too large for a float
    [InlineData("\"NaN\"")]       // float.TryParse accepts these texts
    [InlineData("\"Infinity\"")]
    public void Parse_VoltageOutsidePlausibleRange_IsSkipped(string voltage)
    {
        AssertSkipped($$"""{ "timestamp": "2026-09-27T00:00:00Z", "voltage": {{voltage}} }""", ReportReasons.VoltageOutOfRange);
    }

    [Theory]
    [InlineData("0.01")]
    [InlineData("99999")]
    public void Parse_VoltageJustInsideRange_IsAccepted(string voltage)
    {
        var element = Record($$"""{ "timestamp": "2026-09-27T00:00:00Z", "voltage": {{voltage}} }""");

        Assert.Single(ReadingParser.Parse(element, report));
    }

    [Fact]
    public void Parse_ReadingThatIsNotAnObject_IsSkipped()
    {
        AssertSkipped("33000", ReportReasons.ReadingNotAnObject);
    }

    [Fact]
    public void Parse_InvalidReadings_DoNotAffectValidOnesInTheSameRecord()
    {
        var element = Record("""
            { "timestamp": "2026-09-27T00:00:00Z", "voltage": 33000 },
            { "timestamp": "2026-09-27T01:00:00Z", "voltage": "N/A" },
            { "timestamp": "2026-09-27T02:00:00Z", "voltage": 33100 }
            """);

        var readings = ReadingParser.Parse(element, report);

        Assert.Equal(2, readings.Count);
        Assert.Equal(1, report.Readings.Skipped[ReportReasons.VoltageNotANumber]);
    }

    [Fact]
    public void Parse_DuplicateTimestamps_AreDeduplicated()
    {
        var element = Record("""
            { "timestamp": "2026-09-27T00:00:00Z", "voltage": 33000 },
            { "timestamp": "2026-09-27T00:00:00Z", "voltage": "33000" }
            """);

        var reading = Assert.Single(ReadingParser.Parse(element, report));

        Assert.Equal(33000f, reading.Voltage);
        Assert.Equal(1, report.Readings.Skipped[ReportReasons.DuplicateSameVoltage]);
    }

    [Theory]
    [InlineData("""{ "assetId": 7 }""")]
    [InlineData("""{ "assetId": 7, "voltageReadings": null }""")]
    [InlineData("""{ "assetId": 7, "voltageReadings": "none" }""")]
    public void Parse_ReadingsNotAList_ReturnsNoneWithTransformerNote(string json)
    {
        var readings = ReadingParser.Parse(Json.Parse(json), report);

        Assert.Empty(readings);
        Assert.Equal(1, report.Transformers.Notes[ReportReasons.ReadingsNotAList]);
    }

    [Fact]
    public void Parse_EmptyReadingList_ReturnsNoneWithTransformerNote()
    {
        var readings = ReadingParser.Parse(Record(""), report);

        Assert.Empty(readings);
        Assert.Equal(1, report.Transformers.Notes[ReportReasons.NoReadings]);
    }

    [Theory]
    [InlineData("""{ "voltageReadings": [{}, {}, 3] }""", 3)]
    [InlineData("""{ "voltageReadings": [] }""", 0)]
    [InlineData("""{ "voltageReadings": null }""", 0)]
    [InlineData("""{ }""", 0)]
    [InlineData("""[1, 2]""", 0)]
    public void Count_ReturnsNumberOfEntriesInTheReadingList(string json, int expected)
    {
        Assert.Equal(expected, ReadingParser.Count(Json.Parse(json)));
    }

    private void AssertSkipped(string reading, string reason)
    {
        var readings = ReadingParser.Parse(Record(reading), report);

        Assert.Empty(readings);
        Assert.Equal(new Dictionary<string, int> { [reason] = 1 }, report.Readings.Skipped);
    }

    /// <summary>A transformer record with the given readings (comma-separated JSON values).</summary>
    private static System.Text.Json.JsonElement Record(string readings) =>
        Json.Parse($$"""{ "assetId": 7, "voltageReadings": [ {{readings}} ] }""");

    private static DateTime Utc(int year, int month, int day, int hour) =>
        new(year, month, day, hour, 0, 0, DateTimeKind.Utc);
}
