namespace Ptm.Api.Import;

/// <summary>
/// When a batch is written: after the transformer that brings it to either limit. A transformer is never split
/// across batches, because its readings are de-duplicated together and saved with it.
/// </summary>
/// <param name="Transformers">Transformers per batch.</param>
/// <param name="Readings">Valid readings per batch; keeps memory and the upsert's duration bounded when
/// transformers have years of readings (5 years of hourly readings is 43,800 per transformer).</param>
public record ImportBatchLimits(int Transformers, int Readings)
{
    /// <summary>About 16 MB of readings in memory and a few seconds of database work per batch.</summary>
    public static readonly ImportBatchLimits Default = new(Transformers: 1_000, Readings: 1_000_000);
}
