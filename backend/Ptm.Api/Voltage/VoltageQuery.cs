using System.ComponentModel.DataAnnotations;

namespace Ptm.Api.Voltage;

/// <summary>Time bucket of the chart; each point is the average (and min, max) of the readings in one bucket.</summary>
public enum VoltageBucket
{
    Hour,
    Day,

    /// <summary>ISO week, starting on Monday.</summary>
    Week,
}

/// <summary>
/// Query string of the voltage chart. The limits bound the work of one request whatever the size of the
/// table: at most 10 transformers × 8,784 hourly readings (366 days), and at most 744 points per line.
/// Invalid values are rejected with 400.
/// </summary>
public class VoltageQuery : IValidatableObject
{
    public const int MaxTransformers = 10;
    public static readonly TimeSpan MaxHourlyRange = TimeSpan.FromDays(31);
    public static readonly TimeSpan MaxRange = TimeSpan.FromDays(366);

    /// <summary>The range used when the request gives neither from nor to.</summary>
    public static readonly TimeSpan DefaultRange = TimeSpan.FromDays(7);

    /// <summary>Transformer ids. Repeat the parameter: <c>id=1&amp;id=2</c>. Series come back in this order.</summary>
    [Length(1, MaxTransformers)]
    public List<int> Id { get; set; } = [];

    /// <summary>Start of the range, included. Give it with an offset, e.g. <c>2026-09-01T00:00:00Z</c>.</summary>
    public DateTimeOffset? From { get; set; }

    /// <summary>End of the range, excluded.</summary>
    public DateTimeOffset? To { get; set; }

    public VoltageBucket Bucket { get; set; } = VoltageBucket.Hour;

    public static TimeSpan MaxRangeFor(VoltageBucket bucket) =>
        bucket == VoltageBucket.Hour ? MaxHourlyRange : MaxRange;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (From is null != To is null)
        {
            yield return new ValidationResult(
                "Give both from and to, or neither for the 7 days up to the latest reading.", [nameof(From), nameof(To)]);
        }
        else if (From is { } from && To is { } to)
        {
            var maxRange = MaxRangeFor(Bucket);
            if (from >= to)
            {
                yield return new ValidationResult("from must be before to.", [nameof(From), nameof(To)]);
            }
            else if (to - from > maxRange)
            {
                yield return new ValidationResult(
                    $"The range of {Bucket.ToString().ToLowerInvariant()} buckets is limited to {maxRange.TotalDays} days.",
                    [nameof(From), nameof(To)]);
            }
        }
    }
}
