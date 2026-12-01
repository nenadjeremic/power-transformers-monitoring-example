namespace csharp_ptm.Models;

public class PowerTransformer
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Region { get; set; } = "";
    public TransformerHealth Health { get; set; }
}
