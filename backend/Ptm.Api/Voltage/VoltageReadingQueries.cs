using Microsoft.EntityFrameworkCore;
using Ptm.Api.Data;

namespace Ptm.Api.Voltage;

/// <summary>
/// The chart's SQL. Written as SQL rather than LINQ because time bucketing (date_trunc) has no LINQ
/// equivalent, and because this is the statement whose plan matters. Interpolated values are sent as parameters.
/// </summary>
public static class VoltageReadingQueries
{
    /// <summary>
    /// One row of the bucket query. The snake_case naming convention applies to these properties too,
    /// so the SQL's column aliases are snake_case (TransformerId ← transformer_id).
    /// </summary>
    public record BucketRow(int TransformerId, DateTime Time, double Avg, float Min, float Max, long Count);

    /// <summary>
    /// Average, min, max and count per transformer and bucket in [from, to). Served by the primary key
    /// (transformer_id, timestamp): one index range per transformer.
    /// </summary>
    public static Task<List<BucketRow>> GetBucketsAsync(
        this AppDbContext db, int[] ids, DateTime from, DateTime to, VoltageBucket bucket, CancellationToken ct)
    {
        // The three-argument date_trunc cuts buckets at UTC boundaries, whatever the session's time zone.
        var unit = bucket.ToString().ToLowerInvariant();
        return db.Database.SqlQuery<BucketRow>($"""
            SELECT transformer_id,
                   date_trunc({unit}, timestamp, 'UTC') AS time,
                   avg(voltage) AS avg,
                   min(voltage) AS min,
                   max(voltage) AS max,
                   count(*) AS count
            FROM voltage_readings
            WHERE transformer_id = ANY({ids}) AND timestamp >= {from} AND timestamp < {to}
            GROUP BY 1, 2
            ORDER BY 1, 2
            """).ToListAsync(ct);
    }

    /// <summary>
    /// The default range: the 7 days up to the latest reading of these transformers, so that a chart
    /// opened without a range shows data even when the readings stop before today.
    /// </summary>
    public static async Task<(DateTime From, DateTime To)> GetDefaultRangeAsync(
        this AppDbContext db, int[] ids, CancellationToken ct)
    {
        // max(timestamp) per transformer is one backward step in the primary key; a single max over
        // "transformer_id = ANY(...)" would read every reading of those transformers instead.
        var latest = await db.Database.SqlQuery<DateTime?>($"""
            SELECT max(l.latest) AS "Value"
            FROM unnest({ids}) AS t(id)
            CROSS JOIN LATERAL (SELECT max(timestamp) AS latest FROM voltage_readings WHERE transformer_id = t.id) AS l
            """).SingleAsync(ct);

        // End after the hour of the latest reading (the end is excluded), so that reading is included.
        var end = latest ?? DateTime.UtcNow;
        var to = new DateTime(end.Year, end.Month, end.Day, end.Hour, 0, 0, DateTimeKind.Utc).AddHours(1);
        return (to - VoltageQuery.DefaultRange, to);
    }
}
