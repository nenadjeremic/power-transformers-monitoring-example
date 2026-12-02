using System.Globalization;
using System.Text.Json;
using Ptm.Api.Import.Model;
using Ptm.Api.Import.Reporting;

namespace Ptm.Api.Import.Parsing;

/// <summary>Validates the voltage readings of one source record.</summary>
public static class ReadingParser
{
    /// <summary>Plausibility range for voltages, in volts. The sample data is a 33 kV network (20–43 kV).</summary>
    private const float MinVoltage = 0f;
    private const float MaxVoltage = 100_000f;

    /// <summary>Number of readings in a source record, also for records that are skipped.</summary>
    public static int Count(JsonElement element) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty("voltageReadings", out var readings)
        && readings.ValueKind == JsonValueKind.Array
            ? readings.GetArrayLength()
            : 0;

    /// <summary>Returns the valid readings, de-duplicated; skipped readings are counted in the report.</summary>
    public static List<ParsedReading> Parse(JsonElement element, ImportReport report)
    {
        if (!element.TryGetProperty("voltageReadings", out var readings) || readings.ValueKind != JsonValueKind.Array)
        {
            report.Transformers.Note(ReportReasons.ReadingsNotAList);
            return [];
        }

        if (readings.GetArrayLength() == 0)
        {
            report.Transformers.Note(ReportReasons.NoReadings);
            return [];
        }

        var counts = report.Readings;
        var valid = new List<ParsedReading>(readings.GetArrayLength());
        foreach (var reading in readings.EnumerateArray())
        {
            if (reading.ValueKind != JsonValueKind.Object)
            {
                counts.Skip(ReportReasons.ReadingNotAnObject);
                continue;
            }

            if (!TryParseTimestamp(reading, out var timestamp))
            {
                counts.Skip(ReportReasons.InvalidTimestamp);
                continue;
            }

            var problem = TryParseVoltage(reading, out var voltage);
            if (problem is not null)
            {
                counts.Skip(problem);
                continue;
            }

            valid.Add(new ParsedReading(timestamp, voltage));
        }

        return ReadingDeduplicator.Deduplicate(valid, counts);
    }

    private static bool TryParseTimestamp(JsonElement reading, out DateTime timestamp)
    {
        timestamp = default;
        var raw = reading.GetStringOrNull("timestamp");
        if (raw is null
            || !DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
        {
            return false;
        }

        timestamp = parsed.UtcDateTime;
        return true;
    }

    /// <summary>Returns null when the voltage is valid, otherwise the reason it is not.</summary>
    private static string? TryParseVoltage(JsonElement reading, out float voltage)
    {
        voltage = 0;
        if (!reading.TryGetProperty("voltage", out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return ReportReasons.VoltageNull;
        }

        if (value.ValueKind == JsonValueKind.Number)
        {
            voltage = value.GetSingle();
        }
        else if (value.ValueKind == JsonValueKind.String)
        {
            var text = value.GetString()!.Trim();
            if (text.Length == 0)
            {
                return ReportReasons.VoltageEmpty;
            }

            if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out voltage))
            {
                return ReportReasons.VoltageNotANumber;
            }
        }
        else
        {
            return ReportReasons.VoltageUnexpectedType;
        }

        return float.IsFinite(voltage) && voltage > MinVoltage && voltage < MaxVoltage
            ? null
            : ReportReasons.VoltageOutOfRange;
    }
}
