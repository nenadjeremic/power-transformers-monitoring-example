using Ptm.Api.Data;
using Ptm.Api.Transformers;
using Ptm.Api.Voltage;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Ptm.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AssetsController(AppDbContext db) : ControllerBase
{
    /// <summary>One page of transformers, searched, filtered and sorted in the database.</summary>
    [HttpGet("power-transformers")]
    public async Task<PagedResult<TransformerListItem>> GetPowerTransformers(
        [FromQuery] TransformerQuery query, CancellationToken ct)
    {
        var filtered = db.PowerTransformers.AsNoTracking().Filter(query);

        var total = await filtered.CountAsync(ct);
        var items = await filtered
            .Sort(query)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(t => new TransformerListItem(t.Id, t.AssetId, t.Name, t.Region, t.Health))
            .ToListAsync(ct);

        return new PagedResult<TransformerListItem>(items, total, query.Page, query.PageSize);
    }

    /// <summary>All known regions, sorted, for the region filter.</summary>
    [HttpGet("power-transformers/regions")]
    public async Task<IReadOnlyList<string>> GetRegions(CancellationToken ct)
    {
        return await db.PowerTransformers
            .AsNoTracking()
            .Where(t => t.Region != null)
            .Select(t => t.Region!)
            .Distinct()
            .OrderBy(r => r)
            .ToListAsync(ct);
    }

    /// <summary>Average voltage per time bucket, one series per transformer, for the line chart.</summary>
    [HttpGet("power-transformers/voltage")]
    public async Task<ActionResult<VoltageChart>> GetVoltage([FromQuery] VoltageQuery query, CancellationToken ct)
    {
        var ids = query.Id.Distinct().ToArray();
        var names = await db.PowerTransformers
            .AsNoTracking()
            .Where(t => ids.Contains(t.Id))
            .ToDictionaryAsync(t => t.Id, t => t.Name, ct);

        // An unknown id is an error, not an empty line: it most likely comes from an outdated shared link.
        var unknown = ids.Where(id => !names.ContainsKey(id)).ToList();
        if (unknown.Count > 0)
        {
            ModelState.AddModelError(nameof(query.Id), $"Unknown transformer ids: {string.Join(", ", unknown)}.");
            return ValidationProblem();
        }

        var (from, to) = query.From is { } f && query.To is { } t
            ? (f.UtcDateTime, t.UtcDateTime)
            : await db.GetDefaultRangeAsync(ids, ct);

        var buckets = (await db.GetBucketsAsync(ids, from, to, query.Bucket, ct)).ToLookup(b => b.TransformerId);
        var series = ids
            .Select(id => new VoltageSeries(
                id,
                names[id],
                buckets[id].Select(b => new VoltagePoint(b.Time, b.Avg, b.Min, b.Max, b.Count)).ToList()))
            .ToList();

        return new VoltageChart(from, to, query.Bucket, series);
    }
}
