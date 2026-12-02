using Ptm.Api.Data;
using Ptm.Api.Transformers;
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
}
