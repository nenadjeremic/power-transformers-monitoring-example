using System.Text.Json;
using Ptm.Api.Data;
using Ptm.Api.Import.Model;
using Ptm.Api.Import.Parsing;
using Ptm.Api.Import.Persistence;
using Ptm.Api.Import.Reporting;

namespace Ptm.Api.Import;

/// <summary>
/// Imports transformers and their voltage readings from a JSON file in the sample data format.
/// Running the import again updates existing data instead of creating duplicates.
/// </summary>
public class TransformerImporter(AppDbContext db, TransformerWriter transformerWriter, ReadingBulkWriter readingWriter)
{
    public async Task<ImportReport> ImportAsync(string path, CancellationToken ct = default)
    {
        var report = new ImportReport();
        var parsed = await ReadAsync(path, report, ct);

        // One transaction for transformers and readings: either everything is saved or nothing.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var transformerIds = await transformerWriter.SaveAsync(parsed, report.Transformers, ct);
        await readingWriter.SaveAsync(parsed, transformerIds, report.Readings, ct);
        await transaction.CommitAsync(ct);

        return report;
    }

    /// <summary>Streams the file one transformer at a time; keeps the first record per asset id.</summary>
    private static async Task<ICollection<ParsedTransformer>> ReadAsync(string path, ImportReport report, CancellationToken ct)
    {
        var parsed = new Dictionary<int, ParsedTransformer>();

        await using var stream = File.OpenRead(path);
        await foreach (var element in JsonSerializer.DeserializeAsyncEnumerable<JsonElement>(stream, cancellationToken: ct))
        {
            report.Transformers.Read++;
            var readingsInRecord = ReadingParser.Count(element);
            report.Readings.Read += readingsInRecord;

            var transformer = TransformerParser.Parse(element, report.Transformers);
            if (transformer is null)
            {
                report.Readings.Skip(ReportReasons.TransformerSkipped, readingsInRecord);
                continue;
            }

            if (parsed.TryGetValue(transformer.AssetId, out var first))
            {
                report.Transformers.Skip(first.Transformer.HasSameValues(transformer)
                    ? ReportReasons.DuplicateIdentical
                    : ReportReasons.DuplicateDifferent);
                report.Readings.Skip(ReportReasons.TransformerSkipped, readingsInRecord);
                continue;
            }

            parsed.Add(transformer.AssetId, new ParsedTransformer(transformer, ReadingParser.Parse(element, report)));
        }

        return parsed.Values;
    }
}
