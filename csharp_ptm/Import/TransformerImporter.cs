using System.Globalization;
using System.Text.Json;
using csharp_ptm.Data;
using csharp_ptm.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using NpgsqlTypes;

namespace csharp_ptm.Import;

/// <summary>
/// Imports transformers and their voltage readings from a JSON file in the sample data format.
/// Running the import again updates existing data instead of creating duplicates.
/// </summary>
public class TransformerImporter(AppDbContext db)
{
    /// <summary>Plausibility range for voltages, in volts. The sample data is a 33 kV network (20–43 kV).</summary>
    private const float MinVoltage = 0f;
    private const float MaxVoltage = 100_000f;

    private record ParsedTransformer(PowerTransformer Transformer, List<(DateTime Timestamp, float Voltage)> Readings);

    public async Task<ImportReport> ImportAsync(string path, CancellationToken ct = default)
    {
        var report = new ImportReport();
        var parsed = new Dictionary<int, ParsedTransformer>();

        // Stream the file one transformer at a time instead of loading it whole.
        await using var stream = File.OpenRead(path);
        await foreach (var element in JsonSerializer.DeserializeAsyncEnumerable<JsonElement>(stream, cancellationToken: ct))
        {
            report.Transformers.Read++;
            var readingsInRecord = CountReadings(element);
            report.Readings.Read += readingsInRecord;

            var transformer = ParseTransformer(element, report.Transformers);
            if (transformer is null)
            {
                report.Readings.Skip("transformer skipped", readingsInRecord);
                continue;
            }

            if (parsed.TryGetValue(transformer.AssetId, out var first))
            {
                // Keep the first occurrence of an asset id, including its readings.
                report.Transformers.Skip(SameValues(first.Transformer, transformer)
                    ? "duplicate assetId (identical record)"
                    : "duplicate assetId (different values, first kept)");
                report.Readings.Skip("transformer skipped", readingsInRecord);
                continue;
            }

            parsed.Add(transformer.AssetId, new ParsedTransformer(transformer, ParseReadings(element, report)));
        }

        await SaveAsync(parsed.Values, report, ct);
        return report;
    }

    private static int CountReadings(JsonElement element) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty("voltageReadings", out var readings)
        && readings.ValueKind == JsonValueKind.Array
            ? readings.GetArrayLength()
            : 0;

    /// <summary>Validates and cleans one source record; returns null (and reports why) when it is skipped.</summary>
    private static PowerTransformer? ParseTransformer(JsonElement element, ImportCounts counts)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            counts.Skip("record is not a JSON object");
            return null;
        }

        if (!element.TryGetProperty("assetId", out var assetIdElement)
            || assetIdElement.ValueKind != JsonValueKind.Number
            || !assetIdElement.TryGetInt32(out var assetId)
            || assetId <= 0)
        {
            counts.Skip("missing or invalid assetId");
            return null;
        }

        var rawName = GetString(element, "name");
        if (string.IsNullOrWhiteSpace(rawName))
        {
            counts.Skip("missing name");
            return null;
        }

        var name = rawName.Trim();
        if (name != rawName)
        {
            counts.Fix("name: whitespace trimmed");
        }

        var rawHealth = GetString(element, "health");
        if (!TryParseHealth(rawHealth, out var health))
        {
            counts.Skip("missing or unknown health");
            return null;
        }

        if (rawHealth != health.ToString())
        {
            counts.Fix("health: case or whitespace normalized");
        }

        var rawRegion = GetString(element, "region");
        string? region = null;
        if (string.IsNullOrWhiteSpace(rawRegion))
        {
            counts.Note("region missing (stored as unknown)");
        }
        else
        {
            region = rawRegion.Trim();
            if (region != rawRegion)
            {
                counts.Fix("region: whitespace trimmed");
            }
        }

        return new PowerTransformer { AssetId = assetId, Name = name, Region = region, Health = health };
    }

    /// <summary>
    /// Validates the readings of one transformer and resolves duplicate timestamps:
    /// identical duplicates are kept once; duplicates with different voltages are all skipped,
    /// because there is no way to tell which value is right.
    /// </summary>
    private static List<(DateTime, float)> ParseReadings(JsonElement element, ImportReport report)
    {
        var counts = report.Readings;
        if (!element.TryGetProperty("voltageReadings", out var readings) || readings.ValueKind != JsonValueKind.Array)
        {
            report.Transformers.Note("voltageReadings missing or not a list");
            return [];
        }

        if (readings.GetArrayLength() == 0)
        {
            report.Transformers.Note("transformer without readings");
            return [];
        }

        var byTimestamp = new Dictionary<DateTime, List<float>>();
        foreach (var reading in readings.EnumerateArray())
        {
            if (reading.ValueKind != JsonValueKind.Object)
            {
                counts.Skip("reading is not a JSON object");
                continue;
            }

            if (!TryParseTimestamp(reading, out var timestamp))
            {
                counts.Skip("missing or invalid timestamp");
                continue;
            }

            var problem = TryParseVoltage(reading, out var voltage);
            if (problem is not null)
            {
                counts.Skip(problem);
                continue;
            }

            if (!byTimestamp.TryGetValue(timestamp, out var values))
            {
                byTimestamp[timestamp] = values = [];
            }

            values.Add(voltage);
        }

        var result = new List<(DateTime, float)>(byTimestamp.Count);
        foreach (var (timestamp, values) in byTimestamp)
        {
            if (values.Count == 1)
            {
                result.Add((timestamp, values[0]));
            }
            else if (values.All(v => v == values[0]))
            {
                result.Add((timestamp, values[0]));
                counts.Skip("duplicate timestamp, same voltage (one kept)", values.Count - 1);
            }
            else
            {
                counts.Skip("duplicate timestamp, different voltages (all skipped)", values.Count);
            }
        }

        return result;
    }

    private static bool TryParseTimestamp(JsonElement reading, out DateTime timestamp)
    {
        timestamp = default;
        var raw = GetString(reading, "timestamp");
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
            return "voltage missing or null";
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
                return "voltage empty";
            }

            if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out voltage))
            {
                return "voltage not a number (e.g. N/A, ERR)";
            }
        }
        else
        {
            return "voltage of unexpected type";
        }

        return float.IsFinite(voltage) && voltage > MinVoltage && voltage < MaxVoltage
            ? null
            : "voltage outside plausible range";
    }

    private static string? GetString(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static bool TryParseHealth(string? raw, out TransformerHealth health)
    {
        health = default;
        var value = raw?.Trim();

        // Enum.TryParse also accepts numbers ("2"), which are not valid health values here.
        return !string.IsNullOrEmpty(value)
            && !char.IsDigit(value[0])
            && Enum.TryParse(value, ignoreCase: true, out health)
            && Enum.IsDefined(health);
    }

    private static bool SameValues(PowerTransformer a, PowerTransformer b) =>
        a.Name == b.Name && a.Region == b.Region && a.Health == b.Health;

    /// <summary>Saves transformers and readings in one transaction: either everything is saved or nothing.</summary>
    private async Task SaveAsync(ICollection<ParsedTransformer> parsed, ImportReport report, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var transformerIds = await SaveTransformersAsync(parsed, report.Transformers, ct);
        await SaveReadingsAsync(parsed, transformerIds, report.Readings, transaction, ct);

        await transaction.CommitAsync(ct);
    }

    /// <summary>Inserts new transformers and updates changed ones; returns the database id per asset id.</summary>
    private async Task<Dictionary<int, int>> SaveTransformersAsync(
        ICollection<ParsedTransformer> parsed, ImportCounts counts, CancellationToken ct)
    {
        var assetIds = parsed.Select(p => p.Transformer.AssetId).ToList();
        var existing = await db.PowerTransformers
            .Where(t => assetIds.Contains(t.AssetId))
            .ToDictionaryAsync(t => t.AssetId, ct);

        var saved = new List<PowerTransformer>(parsed.Count);
        foreach (var transformer in parsed.Select(p => p.Transformer))
        {
            if (!existing.TryGetValue(transformer.AssetId, out var current))
            {
                db.PowerTransformers.Add(transformer);
                saved.Add(transformer);
                counts.Inserted++;
            }
            else
            {
                if (SameValues(current, transformer))
                {
                    counts.Unchanged++;
                }
                else
                {
                    current.Name = transformer.Name;
                    current.Region = transformer.Region;
                    current.Health = transformer.Health;
                    counts.Updated++;
                }

                saved.Add(current);
            }
        }

        await db.SaveChangesAsync(ct);

        // After SaveChanges, inserted transformers have their generated ids.
        return saved.ToDictionary(t => t.AssetId, t => t.Id);
    }

    /// <summary>
    /// Bulk-loads readings with PostgreSQL COPY into a temporary staging table, then upserts them:
    /// new readings are inserted, readings with a different voltage are updated, identical ones are left alone.
    /// </summary>
    private async Task SaveReadingsAsync(
        ICollection<ParsedTransformer> parsed,
        Dictionary<int, int> transformerIds,
        ImportCounts counts,
        IDbContextTransaction transaction,
        CancellationToken ct)
    {
        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        var npgsqlTransaction = (NpgsqlTransaction)transaction.GetDbTransaction();

        await using (var create = new NpgsqlCommand(
            "CREATE TEMP TABLE reading_staging (transformer_id integer, timestamp timestamptz, voltage real) ON COMMIT DROP",
            connection, npgsqlTransaction))
        {
            await create.ExecuteNonQueryAsync(ct);
        }

        var staged = 0;
        await using (var writer = await connection.BeginBinaryImportAsync(
            "COPY reading_staging (transformer_id, timestamp, voltage) FROM STDIN (FORMAT BINARY)", ct))
        {
            foreach (var p in parsed)
            {
                var transformerId = transformerIds[p.Transformer.AssetId];
                foreach (var (timestamp, voltage) in p.Readings)
                {
                    await writer.StartRowAsync(ct);
                    await writer.WriteAsync(transformerId, NpgsqlDbType.Integer, ct);
                    await writer.WriteAsync(timestamp, NpgsqlDbType.TimestampTz, ct);
                    await writer.WriteAsync(voltage, NpgsqlDbType.Real, ct);
                    staged++;
                }
            }

            await writer.CompleteAsync(ct);
        }

        // Inserting in primary key order keeps the index pages ~90% full (descending or random order
        // leaves them about half empty) and is faster. xmax = 0 identifies inserted rather than updated rows.
        const string upsert = """
            WITH upserted AS (
                INSERT INTO voltage_readings (transformer_id, timestamp, voltage)
                SELECT transformer_id, timestamp, voltage FROM reading_staging
                ORDER BY transformer_id, timestamp
                ON CONFLICT (transformer_id, timestamp) DO UPDATE SET voltage = EXCLUDED.voltage
                WHERE voltage_readings.voltage IS DISTINCT FROM EXCLUDED.voltage
                RETURNING (xmax = 0) AS inserted
            )
            SELECT count(*) FILTER (WHERE inserted), count(*) FILTER (WHERE NOT inserted) FROM upserted
            """;
        await using var command = new NpgsqlCommand(upsert, connection, npgsqlTransaction) { CommandTimeout = 600 };
        await using var result = await command.ExecuteReaderAsync(ct);
        await result.ReadAsync(ct);
        counts.Inserted = (int)result.GetInt64(0);
        counts.Updated = (int)result.GetInt64(1);
        counts.Unchanged = staged - counts.Inserted - counts.Updated;
    }
}
