using System.ComponentModel.DataAnnotations;
using Ptm.Api.Models;
using Ptm.Api.Transformers;

namespace Ptm.Api.Tests.Transformers;

public class TransformerQueryTests
{
    private static readonly PowerTransformer[] Transformers =
    [
        new() { Id = 1, Name = "Bravo", Region = "York", Health = TransformerHealth.Critical },
        new() { Id = 2, Name = "Alpha", Region = null, Health = TransformerHealth.Excellent },
        new() { Id = 3, Name = "Charlie", Region = "Bristol", Health = TransformerHealth.Fair },
        new() { Id = 4, Name = "Alpha", Region = "York", Health = TransformerHealth.Good },
        new() { Id = 5, Name = "Delta", Region = "Aberdeen", Health = TransformerHealth.Poor },
    ];

    private static int[] SortedIds(TransformerSortField sort, SortDirection dir) =>
        Transformers.AsQueryable()
            .Sort(new TransformerQuery { Sort = sort, Dir = dir })
            .Select(t => t.Id)
            .ToArray();

    [Fact]
    public void Sort_ByName_BreaksTiesById()
    {
        Assert.Equal([2, 4, 1, 3, 5], SortedIds(TransformerSortField.Name, SortDirection.Asc));
    }

    [Fact]
    public void Sort_ByNameDescending_StillBreaksTiesByAscendingId()
    {
        // The tie-break stays ascending so equal names keep a fixed order across pages.
        Assert.Equal([5, 3, 1, 2, 4], SortedIds(TransformerSortField.Name, SortDirection.Desc));
    }

    [Fact]
    public void Sort_ByHealth_UsesSeverityNotAlphabeticalOrder()
    {
        Assert.Equal([2, 4, 3, 5, 1], SortedIds(TransformerSortField.Health, SortDirection.Asc));
        Assert.Equal([1, 5, 3, 4, 2], SortedIds(TransformerSortField.Health, SortDirection.Desc));
    }

    [Theory]
    [InlineData(SortDirection.Asc, new[] { 5, 3, 1, 4, 2 })]
    [InlineData(SortDirection.Desc, new[] { 1, 4, 3, 5, 2 })]
    public void Sort_ByRegion_PutsMissingRegionLastInBothDirections(SortDirection dir, int[] expected)
    {
        Assert.Equal(expected, SortedIds(TransformerSortField.Region, dir));
    }

    [Theory]
    [InlineData("T1", "T1")]
    [InlineData("50%", @"50\%")]
    [InlineData("a_b", @"a\_b")]
    [InlineData(@"c:\x", @"c:\\x")]
    public void EscapeLikePattern_EscapesWildcardsAndEscapeCharacter(string input, string expected)
    {
        Assert.Equal(expected, TransformerQueryExtensions.EscapeLikePattern(input));
    }

    [Fact]
    public void Validation_Defaults_AreValid()
    {
        Assert.Empty(Validate(new TransformerQuery()));
    }

    [Theory]
    [InlineData(0, 25, nameof(TransformerQuery.Page))]
    [InlineData(1, 0, nameof(TransformerQuery.PageSize))]
    [InlineData(1, TransformerQuery.MaxPageSize + 1, nameof(TransformerQuery.PageSize))]
    public void Validation_RejectsPageOutOfRange(int page, int pageSize, string member)
    {
        var errors = Validate(new TransformerQuery { Page = page, PageSize = pageSize });

        Assert.Contains(errors, e => e.MemberNames.Contains(member));
    }

    [Fact]
    public void Validation_RejectsTooLongSearch()
    {
        var errors = Validate(new TransformerQuery { Search = new string('x', TransformerQuery.MaxSearchLength + 1) });

        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(TransformerQuery.Search)));
    }

    [Fact]
    public void Validation_RejectsTooManyRegions()
    {
        var regions = Enumerable.Range(0, TransformerQuery.MaxRegions + 1).Select(i => $"R{i}").ToList();

        var errors = Validate(new TransformerQuery { Region = regions });

        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(TransformerQuery.Region)));
    }

    private static List<ValidationResult> Validate(TransformerQuery query)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(query, new ValidationContext(query), results, validateAllProperties: true);
        return results;
    }
}
