namespace csharp_ptm.Models;

public class PowerTransformer
{
    public int Id { get; set; }

    /// <summary>The transformer's id in the source data; unique, used to recognize it on re-import.</summary>
    public int AssetId { get; set; }

    public string Name { get; set; } = "";

    /// <summary>Null when the source data has no region.</summary>
    public string? Region { get; set; }

    public TransformerHealth Health { get; set; }
}
