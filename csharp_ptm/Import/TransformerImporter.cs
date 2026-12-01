using System.Text.Json;
using csharp_ptm.Data;
using csharp_ptm.Models;
using Microsoft.EntityFrameworkCore;

namespace csharp_ptm.Import;

/// <summary>
/// Imports transformers (asset id, name, region, health) from a JSON file in the sample data format.
/// Voltage readings are not imported yet. Running the import again updates existing transformers
/// instead of creating duplicates.
/// </summary>
public class TransformerImporter(AppDbContext db)
{
    public async Task<ImportReport> ImportAsync(string path, CancellationToken ct = default)
    {
        var report = new ImportReport();
        var parsed = new Dictionary<int, PowerTransformer>();

        // Stream the file one transformer at a time, so memory stays low for large files.
        await using var stream = File.OpenRead(path);
        await foreach (var element in JsonSerializer.DeserializeAsyncEnumerable<JsonElement>(stream, cancellationToken: ct))
        {
            report.Read++;
            var transformer = Parse(element, report);
            if (transformer is null)
            {
                continue;
            }

            if (parsed.TryGetValue(transformer.AssetId, out var first))
            {
                // Keep the first occurrence of an asset id.
                report.Skip(SameValues(first, transformer)
                    ? "duplicate assetId (identical record)"
                    : "duplicate assetId (different values, first kept)");
                continue;
            }

            parsed.Add(transformer.AssetId, transformer);
        }

        await SaveAsync(parsed.Values, report, ct);
        return report;
    }

    /// <summary>Validates and cleans one source record; returns null (and reports why) when it is skipped.</summary>
    private static PowerTransformer? Parse(JsonElement element, ImportReport report)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            report.Skip("record is not a JSON object");
            return null;
        }

        if (!element.TryGetProperty("assetId", out var assetIdElement)
            || assetIdElement.ValueKind != JsonValueKind.Number
            || !assetIdElement.TryGetInt32(out var assetId)
            || assetId <= 0)
        {
            report.Skip("missing or invalid assetId");
            return null;
        }

        var rawName = GetString(element, "name");
        if (string.IsNullOrWhiteSpace(rawName))
        {
            report.Skip("missing name");
            return null;
        }

        var name = rawName.Trim();
        if (name != rawName)
        {
            report.Fix("name: whitespace trimmed");
        }

        var rawHealth = GetString(element, "health");
        if (!TryParseHealth(rawHealth, out var health))
        {
            report.Skip("missing or unknown health");
            return null;
        }

        if (rawHealth != health.ToString())
        {
            report.Fix("health: case or whitespace normalized");
        }

        var rawRegion = GetString(element, "region");
        string? region = null;
        if (string.IsNullOrWhiteSpace(rawRegion))
        {
            report.Note("region missing (stored as unknown)");
        }
        else
        {
            region = rawRegion.Trim();
            if (region != rawRegion)
            {
                report.Fix("region: whitespace trimmed");
            }
        }

        return new PowerTransformer { AssetId = assetId, Name = name, Region = region, Health = health };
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

    /// <summary>Inserts new transformers and updates changed ones, in one transaction.</summary>
    private async Task SaveAsync(ICollection<PowerTransformer> transformers, ImportReport report, CancellationToken ct)
    {
        var assetIds = transformers.Select(t => t.AssetId).ToList();
        var existing = await db.PowerTransformers
            .Where(t => assetIds.Contains(t.AssetId))
            .ToDictionaryAsync(t => t.AssetId, ct);

        foreach (var transformer in transformers)
        {
            if (!existing.TryGetValue(transformer.AssetId, out var current))
            {
                db.PowerTransformers.Add(transformer);
                report.Inserted++;
            }
            else if (SameValues(current, transformer))
            {
                report.Unchanged++;
            }
            else
            {
                current.Name = transformer.Name;
                current.Region = transformer.Region;
                current.Health = transformer.Health;
                report.Updated++;
            }
        }

        // SaveChanges runs all inserts and updates in a single transaction.
        await db.SaveChangesAsync(ct);
    }
}
