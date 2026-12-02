using System.ComponentModel.DataAnnotations;
using Ptm.Api.Models;

namespace Ptm.Api.Transformers;

public enum TransformerSortField
{
    Name,
    Region,
    Health,
}

public enum SortDirection
{
    Asc,
    Desc,
}

/// <summary>
/// Query string of the transformer list: search, filters, sorting and paging.
/// Invalid values (unknown sort field or health, page size over the limit) are rejected with 400.
/// </summary>
public class TransformerQuery
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;
    public const int MaxSearchLength = 100;
    public const int MaxRegions = 50;

    /// <summary>Case-insensitive substring of the name.</summary>
    [MaxLength(MaxSearchLength)]
    public string? Search { get; set; }

    /// <summary>Only these regions (any of them). Repeat the parameter: <c>region=York&amp;region=Leeds</c>.</summary>
    [MaxLength(MaxRegions)]
    public List<string> Region { get; set; } = [];

    /// <summary>Only these health values (any of them). Repeat the parameter: <c>health=Poor&amp;health=Critical</c>.</summary>
    public List<TransformerHealth> Health { get; set; } = [];

    public TransformerSortField Sort { get; set; } = TransformerSortField.Name;

    public SortDirection Dir { get; set; } = SortDirection.Asc;

    /// <summary>1-based.</summary>
    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, MaxPageSize)]
    public int PageSize { get; set; } = DefaultPageSize;
}
