using Ptm.Api.Import.Model;
using Ptm.Api.Models;

namespace Ptm.Api.Tests.Import.Model;

public class PowerTransformerExtensionsTests
{
    private static PowerTransformer Transformer(string name = "T1", string? region = "Glasgow",
        TransformerHealth health = TransformerHealth.Good, int id = 1, int assetId = 7) =>
        new() { Id = id, AssetId = assetId, Name = name, Region = region, Health = health };

    [Fact]
    public void HasSameValues_SameImportedFields_IsTrueEvenWithDifferentIds()
    {
        // Ids are not imported fields: a record from the file has no database id yet.
        Assert.True(Transformer(id: 1).HasSameValues(Transformer(id: 0)));
    }

    [Fact]
    public void HasSameValues_BothRegionsMissing_IsTrue()
    {
        Assert.True(Transformer(region: null).HasSameValues(Transformer(region: null)));
    }

    [Theory]
    [InlineData("T2", "Glasgow", TransformerHealth.Good)]
    [InlineData("T1", "Leeds", TransformerHealth.Good)]
    [InlineData("T1", null, TransformerHealth.Good)]
    [InlineData("T1", "Glasgow", TransformerHealth.Poor)]
    public void HasSameValues_DifferentName_RegionOrHealth_IsFalse(string name, string? region, TransformerHealth health)
    {
        Assert.False(Transformer().HasSameValues(Transformer(name, region, health)));
    }
}
