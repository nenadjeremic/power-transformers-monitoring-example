using Ptm.Api.Import.Model;
using Ptm.Api.Import.Parsing;
using Ptm.Api.Import.Reporting;

namespace Ptm.Api.Tests.Import.Parsing;

public class ReadingDeduplicatorTests
{
    private static readonly DateTime Hour0 = new(2026, 9, 27, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Hour1 = Hour0.AddHours(1);

    private readonly ImportCounts counts = new();

    [Fact]
    public void Deduplicate_IdenticalDuplicates_KeepsOneAndCountsTheRest()
    {
        ParsedReading reading = new(Hour0, 33000f);

        var result = ReadingDeduplicator.Deduplicate([reading, reading, reading, new(Hour1, 33100f)], counts);

        Assert.Equal([reading, new(Hour1, 33100f)], result.OrderBy(r => r.Timestamp));
        Assert.Equal(new Dictionary<string, long> { [ReportReasons.DuplicateSameVoltage] = 2 }, counts.Skipped);
    }

    [Fact]
    public void Deduplicate_ConflictingDuplicates_SkipsAllReadingsOfThatTimestamp()
    {
        // Two readings agree, a third does not: there is still no way to tell which value is right.
        var result = ReadingDeduplicator.Deduplicate(
            [new(Hour0, 33000f), new(Hour0, 33000f), new(Hour0, 33500f), new(Hour1, 33100f)], counts);

        Assert.Equal([new(Hour1, 33100f)], result);
        Assert.Equal(new Dictionary<string, long> { [ReportReasons.DuplicateDifferentVoltage] = 3 }, counts.Skipped);
    }
}
