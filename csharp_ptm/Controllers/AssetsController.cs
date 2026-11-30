using Microsoft.AspNetCore.Mvc;

namespace csharp_ptm.Controllers;

public class PowerTransformer
{
    public string Name { get; set; } = "";
}

[ApiController]
[Route("api/[controller]")]
public class AssetsController : ControllerBase
{
    [HttpGet("power-transformers")]
    public IEnumerable<PowerTransformer> GetPowerTransformers()
    {
        return
        [
            new() { Name = "Oakham Grid T1" },
            new() { Name = "Oakham Grid T2" },
            new() { Name = "Riverside T1" },
        ];
    }
}
