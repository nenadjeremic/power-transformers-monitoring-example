namespace Ptm.Api.Voltage;

/// <summary>The chart data: one series per requested transformer, and the range actually used.</summary>
public record VoltageChart(DateTime From, DateTime To, VoltageBucket Bucket, IReadOnlyList<VoltageSeries> Series);

/// <summary>
/// The buckets of one transformer, in time order. A bucket without readings is left out, so the client
/// can show a gap there instead of a line drawn across missing data.
/// </summary>
public record VoltageSeries(int Id, string Name, IReadOnlyList<VoltagePoint> Points);

/// <summary>One bucket. <see cref="Time"/> is its start (UTC); <see cref="Count"/> shows partial buckets.</summary>
public record VoltagePoint(DateTime Time, double Avg, float Min, float Max, long Count);
