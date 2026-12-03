using System.Text.Json;
using Ptm.Api.Data;
using Ptm.Api.Import.Model;
using Ptm.Api.Import.Parsing;
using Ptm.Api.Import.Persistence;
using Ptm.Api.Import.Reporting;
using Ptm.Api.Models;

namespace Ptm.Api.Import;

/// <summary>
/// Imports transformers and their voltage readings from a JSON file in the sample data format.
/// Running the import again updates existing data instead of creating duplicates.
/// </summary>
/// <remarks>
/// The file is streamed and saved in batches, each in its own transaction, so memory and the duration of each
/// database statement stay bounded whatever the file size. If the import stops halfway, the batches already
/// saved stay; because the import is idempotent, running it again completes the rest.
/// </remarks>
public class TransformerImporter(AppDbContext db, TransformerWriter transformerWriter, ReadingBulkWriter readingWriter)
{
    public ImportBatchLimits BatchLimits { get; init; } = ImportBatchLimits.Default;

    public async Task<ImportReport> ImportAsync(string path, CancellationToken ct = default)
    {
        var report = new ImportReport();

        // The first record per asset id, without its readings: a repeated asset id is reported as a duplicate
        // even when the first record was in an earlier batch.
        var seen = new Dictionary<int, PowerTransformer>();
        var batch = new List<ParsedTransformer>();
        var batchReadings = 0;

        await using var stream = File.OpenRead(path);
        try
        {
            await foreach (var element in JsonSerializer.DeserializeAsyncEnumerable<JsonElement>(stream, cancellationToken: ct))
            {
                var parsed = Parse(element, seen, report);
                if (parsed is null)
                {
                    continue;
                }

                batch.Add(parsed);
                batchReadings += parsed.Readings.Count;
                if (batch.Count >= BatchLimits.Transformers || batchReadings >= BatchLimits.Readings)
                {
                    await SaveBatchAsync(batch, report, ct);
                    batch.Clear();
                    batchReadings = 0;
                }
            }
        }
        catch (JsonException e)
        {
            // A truncated file, or one that is not a JSON array. Every record read before the break is complete
            // and validated, so it is still saved below; the report then says where the file broke, instead of
            // the import ending with a stack trace.
            report.FileError = $"the file is not a valid JSON array of transformers (stopped after record {report.Transformers.Read:N0}): {e.Message}";
        }

        if (batch.Count > 0)
        {
            await SaveBatchAsync(batch, report, ct);
        }

        return report;
    }

    /// <summary>Validates one source record; returns null when it is skipped (the reason is counted).</summary>
    private static ParsedTransformer? Parse(JsonElement element, Dictionary<int, PowerTransformer> seen, ImportReport report)
    {
        report.Transformers.Read++;
        var readingsInRecord = ReadingParser.Count(element);
        report.Readings.Read += readingsInRecord;

        var transformer = TransformerParser.Parse(element, report.Transformers);
        if (transformer is null)
        {
            report.Readings.Skip(ReportReasons.TransformerSkipped, readingsInRecord);
            return null;
        }

        if (seen.TryGetValue(transformer.AssetId, out var first))
        {
            report.Transformers.Skip(first.HasSameValues(transformer)
                ? ReportReasons.DuplicateIdentical
                : ReportReasons.DuplicateDifferent);
            report.Readings.Skip(ReportReasons.TransformerSkipped, readingsInRecord);
            return null;
        }

        seen.Add(transformer.AssetId, transformer);
        return new ParsedTransformer(transformer, ReadingParser.Parse(element, report));
    }

    /// <summary>Saves one batch in its own transaction: the transformers and their readings together.</summary>
    private async Task SaveBatchAsync(List<ParsedTransformer> batch, ImportReport report, CancellationToken ct)
    {
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            var transformerIds = await transformerWriter.SaveAsync(batch, report.Transformers, ct);
            await readingWriter.SaveAsync(batch, transformerIds, report.Readings, ct);
            await transaction.CommitAsync(ct);
        }

        // Otherwise EF Core keeps tracking every saved transformer, and each SaveChanges gets slower.
        db.ChangeTracker.Clear();
    }
}
