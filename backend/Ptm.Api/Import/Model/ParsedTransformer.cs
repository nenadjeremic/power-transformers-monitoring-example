using Ptm.Api.Models;

namespace Ptm.Api.Import.Model;

/// <summary>A validated transformer from the source file, with its validated and de-duplicated readings.</summary>
public record ParsedTransformer(PowerTransformer Transformer, List<ParsedReading> Readings);
