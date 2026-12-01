using Ptm.Api.Models;

namespace Ptm.Api.Import.Model;

public static class PowerTransformerExtensions
{
    /// <summary>True when the imported fields (name, region, health) are equal.</summary>
    public static bool HasSameValues(this PowerTransformer a, PowerTransformer b) =>
        a.Name == b.Name && a.Region == b.Region && a.Health == b.Health;
}
