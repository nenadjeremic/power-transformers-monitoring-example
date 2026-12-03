using Ptm.Api.Data;
using Ptm.Api.Import.Model;
using Ptm.Api.Import.Reporting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using NpgsqlTypes;

namespace Ptm.Api.Import.Persistence;

/// <summary>
/// Bulk-loads one batch of readings with PostgreSQL COPY into a temporary staging table, then upserts them:
/// new readings are inserted, readings with a different voltage are updated, identical ones are left alone.
/// Must run inside the batch's transaction; the staging table is dropped at commit.
/// </summary>
public class ReadingBulkWriter(AppDbContext db)
{
    // Inserting in primary key order keeps the index pages ~90% full (descending or random order
    // leaves them about half empty) and is faster. xmax = 0 identifies inserted rather than updated rows.
    private const string UpsertSql = """
        WITH upserted AS (
            INSERT INTO voltage_readings (transformer_id, timestamp, voltage)
            SELECT transformer_id, timestamp, voltage FROM reading_staging
            ORDER BY transformer_id, timestamp
            ON CONFLICT (transformer_id, timestamp) DO UPDATE SET voltage = EXCLUDED.voltage
            WHERE voltage_readings.voltage IS DISTINCT FROM EXCLUDED.voltage
            RETURNING (xmax = 0) AS inserted
        )
        SELECT count(*) FILTER (WHERE inserted), count(*) FILTER (WHERE NOT inserted) FROM upserted
        """;

    public async Task SaveAsync(
        ICollection<ParsedTransformer> parsed,
        IReadOnlyDictionary<int, int> transformerIds,
        ImportCounts counts,
        CancellationToken ct)
    {
        var transaction = db.Database.CurrentTransaction
            ?? throw new InvalidOperationException("Readings must be saved inside a transaction.");
        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        var npgsqlTransaction = (NpgsqlTransaction)transaction.GetDbTransaction();

        await using (var create = new NpgsqlCommand(
            "CREATE TEMP TABLE reading_staging (transformer_id integer, timestamp timestamptz, voltage real) ON COMMIT DROP",
            connection, npgsqlTransaction))
        {
            await create.ExecuteNonQueryAsync(ct);
        }

        var staged = await CopyToStagingAsync(connection, parsed, transformerIds, ct);

        await using var upsert = new NpgsqlCommand(UpsertSql, connection, npgsqlTransaction) { CommandTimeout = 600 };
        await using var result = await upsert.ExecuteReaderAsync(ct);
        await result.ReadAsync(ct);
        var inserted = result.GetInt64(0);
        var updated = result.GetInt64(1);
        counts.Inserted += inserted;
        counts.Updated += updated;
        counts.Unchanged += staged - inserted - updated;
    }

    /// <summary>Writes all readings with the binary COPY protocol; returns the number of rows written.</summary>
    private static async Task<long> CopyToStagingAsync(
        NpgsqlConnection connection,
        ICollection<ParsedTransformer> parsed,
        IReadOnlyDictionary<int, int> transformerIds,
        CancellationToken ct)
    {
        var staged = 0L;
        await using var writer = await connection.BeginBinaryImportAsync(
            "COPY reading_staging (transformer_id, timestamp, voltage) FROM STDIN (FORMAT BINARY)", ct);

        foreach (var p in parsed)
        {
            var transformerId = transformerIds[p.Transformer.AssetId];
            foreach (var reading in p.Readings)
            {
                await writer.StartRowAsync(ct);
                await writer.WriteAsync(transformerId, NpgsqlDbType.Integer, ct);
                await writer.WriteAsync(reading.Timestamp, NpgsqlDbType.TimestampTz, ct);
                await writer.WriteAsync(reading.Voltage, NpgsqlDbType.Real, ct);
                staged++;
            }
        }

        await writer.CompleteAsync(ct);
        return staged;
    }
}
