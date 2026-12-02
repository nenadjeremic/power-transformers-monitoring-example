namespace Ptm.Api.Transformers;

/// <summary>One page of a list, with the total number of matching items for the pager.</summary>
public record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

/// <summary>A transformer row of the table.</summary>
public record TransformerListItem(int Id, int AssetId, string Name, string? Region, Models.TransformerHealth Health);
