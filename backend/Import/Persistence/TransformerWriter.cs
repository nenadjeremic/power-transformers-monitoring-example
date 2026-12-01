using Ptm.Api.Data;
using Ptm.Api.Import.Model;
using Ptm.Api.Import.Reporting;
using Ptm.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Ptm.Api.Import.Persistence;

/// <summary>Inserts new transformers and updates changed ones, with EF Core.</summary>
public class TransformerWriter(AppDbContext db)
{
    /// <summary>Saves the transformers; returns the database id per asset id, needed for the readings.</summary>
    public async Task<Dictionary<int, int>> SaveAsync(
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
                if (current.HasSameValues(transformer))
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
}
