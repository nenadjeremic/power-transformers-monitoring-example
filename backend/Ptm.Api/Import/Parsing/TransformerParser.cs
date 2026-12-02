using System.Text.Json;
using Ptm.Api.Import.Reporting;
using Ptm.Api.Models;

namespace Ptm.Api.Import.Parsing;

/// <summary>Validates and cleans the transformer fields of one source record.</summary>
public static class TransformerParser
{
    /// <summary>Returns the cleaned transformer, or null (and reports why) when the record is skipped.</summary>
    public static PowerTransformer? Parse(JsonElement element, ImportCounts counts)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            counts.Skip(ReportReasons.NotAnObject);
            return null;
        }

        if (!element.TryGetProperty("assetId", out var assetIdElement)
            || assetIdElement.ValueKind != JsonValueKind.Number
            || !assetIdElement.TryGetInt32(out var assetId)
            || assetId <= 0)
        {
            counts.Skip(ReportReasons.InvalidAssetId);
            return null;
        }

        var rawName = element.GetStringOrNull("name");
        if (string.IsNullOrWhiteSpace(rawName))
        {
            counts.Skip(ReportReasons.MissingName);
            return null;
        }

        var name = rawName.Trim();
        if (name != rawName)
        {
            counts.Fix(ReportReasons.NameTrimmed);
        }

        var rawHealth = element.GetStringOrNull("health");
        if (!TryParseHealth(rawHealth, out var health))
        {
            counts.Skip(ReportReasons.InvalidHealth);
            return null;
        }

        if (rawHealth != health.ToString())
        {
            counts.Fix(ReportReasons.HealthNormalized);
        }

        var rawRegion = element.GetStringOrNull("region");
        string? region = null;
        if (string.IsNullOrWhiteSpace(rawRegion))
        {
            counts.Note(ReportReasons.RegionMissing);
        }
        else
        {
            region = rawRegion.Trim();
            if (region != rawRegion)
            {
                counts.Fix(ReportReasons.RegionTrimmed);
            }
        }

        return new PowerTransformer { AssetId = assetId, Name = name, Region = region, Health = health };
    }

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
}
