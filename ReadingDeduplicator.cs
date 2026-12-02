using Ptm.Api.Import.Model;
using Ptm.Api.Import.Reporting;

namespace Ptm.Api.Import.Parsing;

/// <summary>
/// Resolves readings with the same timestamp: identical duplicates are kept once; duplicates with
/// different voltages are all skipped, because there is no way to tell which value is right.
/// </summary>
public static class ReadingDeduplicator
{
    public static List<ParsedReading> Deduplicate(IEnumerable<ParsedReading> readings, ImportCounts counts)
    {
        var byTimestamp = new Dictionary<DateTime, List<float>>();
        foreach (var reading in readings)
        {
            if (!byTimestamp.TryGetValue(reading.Timestamp, out var voltages))
            {
                byTimestamp[reading.Timestamp] = voltages = [];
            }

            voltages.Add(reading.Voltage);
        }

        var result = new List<ParsedReading>(byTimestamp.Count);
        foreach (var (timestamp, voltages) in byTimestamp)
        {
            if (voltages.Count == 1)
            {
                result.Add(new ParsedReading(timestamp, voltages[0]));
            }
            else if (voltages.All(v => v == voltages[0]))
            {
                result.Add(new ParsedReading(timestamp, voltages[0]));
                counts.Skip(ReportReasons.DuplicateSameVoltage, voltages.Count - 1);
            }
            else
            {
                counts.Skip(ReportReasons.DuplicateDifferentVoltage, voltages.Count);
            }
        }

        return result;
    }
}
