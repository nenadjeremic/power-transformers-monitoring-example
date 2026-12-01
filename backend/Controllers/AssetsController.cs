using Ptm.Api.Data;
using Ptm.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Ptm.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AssetsController(AppDbContext db) : ControllerBase
{
    [HttpGet("power-transformers")]
    public async Task<IEnumerable<PowerTransformer>> GetPowerTransformers()
    {
        return await db.PowerTransformers
            .AsNoTracking()
            .OrderBy(t => t.Name)
            .ToListAsync();
    }
}
