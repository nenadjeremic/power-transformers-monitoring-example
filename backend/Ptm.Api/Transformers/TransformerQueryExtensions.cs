using Ptm.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Ptm.Api.Transformers;

/// <summary>Translates a <see cref="TransformerQuery"/> into SQL: filters, search and a stable sort order.</summary>
public static class TransformerQueryExtensions
{
    public static IQueryable<PowerTransformer> Filter(this IQueryable<PowerTransformer> source, TransformerQuery query)
    {
        var search = query.Search?.Trim();
        if (!string.IsNullOrEmpty(search))
        {
            // ILIKE '%term%' is served by the trigram index on name (pg_trgm).
            var pattern = $"%{EscapeLikePattern(search)}%";
            source = source.Where(t => EF.Functions.ILike(t.Name, pattern, @"\"));
        }

        if (query.Region.Count > 0)
        {
            var regions = query.Region.Distinct().ToList();
            source = source.Where(t => t.Region != null && regions.Contains(t.Region));
        }

        if (query.Health.Count > 0)
        {
            var health = query.Health.Distinct().ToList();
            source = source.Where(t => health.Contains(t.Health));
        }

        return source;
    }

    /// <summary>
    /// Sorts by the requested field, then by id, so that rows with equal values keep the same order
    /// from page to page. Health sorts by severity (Excellent → Critical), not alphabetically;
    /// transformers without a region come last in both directions.
    /// </summary>
    public static IOrderedQueryable<PowerTransformer> Sort(this IQueryable<PowerTransformer> source, TransformerQuery query)
    {
        var asc = query.Dir == SortDirection.Asc;
        var sorted = query.Sort switch
        {
            TransformerSortField.Region => source
                .OrderBy(t => t.Region == null)
                .ThenBy(t => t.Region, asc),
            TransformerSortField.Health => source.OrderBy(t =>
                t.Health == TransformerHealth.Excellent ? 0 :
                t.Health == TransformerHealth.Good ? 1 :
                t.Health == TransformerHealth.Fair ? 2 :
                t.Health == TransformerHealth.Poor ? 3 : 4, asc),
            _ => source.OrderBy(t => t.Name, asc),
        };

        return sorted.ThenBy(t => t.Id);
    }

    /// <summary>Escapes the LIKE wildcards % and _ (and the escape character itself) in user input.</summary>
    public static string EscapeLikePattern(string text) =>
        text.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");

    private static IOrderedQueryable<T> OrderBy<T, TKey>(
        this IQueryable<T> source, System.Linq.Expressions.Expression<Func<T, TKey>> key, bool asc) =>
        asc ? source.OrderBy(key) : source.OrderByDescending(key);

    private static IOrderedQueryable<T> ThenBy<T, TKey>(
        this IOrderedQueryable<T> source, System.Linq.Expressions.Expression<Func<T, TKey>> key, bool asc) =>
        asc ? source.ThenBy(key) : source.ThenByDescending(key);
}
