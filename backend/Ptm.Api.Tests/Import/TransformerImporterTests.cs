using Microsoft.EntityFrameworkCore;
using Ptm.Api.Import;
using Ptm.Api.Import.Parsing;
using Ptm.Api.Import.Persistence;
using Ptm.Api.Import.Reporting;
using Ptm.Api.Models;
using Ptm.Api.Tests.Database;

namespace Ptm.Api.Tests.Import;

/// <summary>The whole import, from a JSON file into PostgreSQL.</summary>
public class TransformerImporterTests(PostgresContainer postgres) : IAsyncLifetime, IDisposable
{
    private static readonly DateTime Hour0 = new(2026, 9, 27, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// Two valid transformers, with the kinds of problems found in field data: a non-numeric voltage,
    /// a bad timestamp, untidy text, duplicate and conflicting readings, a record without a name,
    /// a repeated asset id and an entry that is not an object.
    /// </summary>
    private const string DirtyFile = """
        [
          { "assetId": 1, "name": "Ashbury T1", "region": "York", "health": "Good",
            "voltageReadings": [
              { "timestamp": "2026-09-27T00:00:00Z", "voltage": "33000" },
              { "timestamp": "2026-09-27T01:00:00Z", "voltage": 33100.5 },
              { "timestamp": "2026-09-27T02:00:00Z", "voltage": "N/A" },
              { "timestamp": "not a date", "voltage": "33000" }
            ] },
          { "assetId": 2, "name": "  Belgate T2 ", "health": " critical ",
            "voltageReadings": [
              { "timestamp": "2026-09-27T00:00:00Z", "voltage": "32000" },
              { "timestamp": "2026-09-27T00:00:00Z", "voltage": "32000" },
              { "timestamp": "2026-09-27T01:00:00Z", "voltage": "32000" },
              { "timestamp": "2026-09-27T01:00:00Z", "voltage": "35000" }
            ] },
          { "assetId": 3, "health": "Good",
            "voltageReadings": [ { "timestamp": "2026-09-27T00:00:00Z", "voltage": "33000" } ] },
          { "assetId": 1, "name": "Ashbury T1 (copy)", "region": "York", "health": "Poor", "voltageReadings": [] },
          42
        ]
        """;

    private readonly List<string> files = [];
    private string connectionString = "";

    public async ValueTask InitializeAsync() => connectionString = await postgres.CreateDatabaseAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    public void Dispose() => files.ForEach(File.Delete);

    /// <summary>
    /// The same result in one batch and in several: with at most 2 readings per batch, transformer 1 (2 valid
    /// readings) is saved on its own, so its repeated asset id is found after its batch was committed, and
    /// transformer 2 is saved in the final, partly filled batch.
    /// </summary>
    [Theory]
    [InlineData(1_000, 1_000_000)]
    [InlineData(1_000, 2)]
    public async Task Import_DirtyFile_SavesValidDataAndReportsWhatWasSkippedOrFixed(int batchTransformers, int batchReadings)
    {
        var report = await ImportAsync(DirtyFile, new ImportBatchLimits(batchTransformers, batchReadings));

        await using var db = PostgresContainer.CreateDbContext(connectionString);
        var transformers = await db.PowerTransformers.OrderBy(t => t.AssetId).ToListAsync(TestContext.Current.CancellationToken);
        Assert.Collection(transformers,
            t => Assert.Equal((1, "Ashbury T1", "York", TransformerHealth.Good), (t.AssetId, t.Name, t.Region, t.Health)),
            t => Assert.Equal((2, "Belgate T2", (string?)null, TransformerHealth.Critical), (t.AssetId, t.Name, t.Region, t.Health)));

        var readings = await ReadingsAsync(db);
        Assert.Equal(
            [(1, Hour0, 33000f), (1, Hour0.AddHours(1), 33100.5f), (2, Hour0, 32000f)],
            readings);

        Assert.Equal(5, report.Transformers.Read);
        Assert.Equal(2, report.Transformers.Inserted);
        Assert.Equal(new Dictionary<string, long>
        {
            [ReportReasons.MissingName] = 1,
            [ReportReasons.DuplicateDifferent] = 1,
            [ReportReasons.NotAnObject] = 1,
        }, report.Transformers.Skipped);
        Assert.Equal(new Dictionary<string, long>
        {
            [ReportReasons.NameTrimmed] = 1,
            [ReportReasons.HealthNormalized] = 1,
        }, report.Transformers.Fixed);

        Assert.Equal(9, report.Readings.Read);
        Assert.Equal(3, report.Readings.Inserted);
        Assert.Equal(new Dictionary<string, long>
        {
            [ReportReasons.VoltageNotANumber] = 1,
            [ReportReasons.InvalidTimestamp] = 1,
            [ReportReasons.DuplicateSameVoltage] = 1,
            [ReportReasons.DuplicateDifferentVoltage] = 2,
            [ReportReasons.TransformerSkipped] = 1,
        }, report.Readings.Skipped);
    }

    [Fact]
    public async Task Import_SameFileAgain_CreatesNoDuplicates()
    {
        await ImportAsync(DirtyFile);

        var report = await ImportAsync(DirtyFile);

        Assert.Equal((0, 0, 2), (report.Transformers.Inserted, report.Transformers.Updated, report.Transformers.Unchanged));
        Assert.Equal((0, 0, 3), (report.Readings.Inserted, report.Readings.Updated, report.Readings.Unchanged));

        await using var db = PostgresContainer.CreateDbContext(connectionString);
        Assert.Equal(2, await db.PowerTransformers.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(3, await db.VoltageReadings.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Import_ChangedFile_UpdatesExistingRecordsAndAddsNewReadings()
    {
        await ImportAsync("""
            [ { "assetId": 1, "name": "Ashbury T1", "region": "York", "health": "Good",
                "voltageReadings": [
                  { "timestamp": "2026-09-27T00:00:00Z", "voltage": "33000" },
                  { "timestamp": "2026-09-27T01:00:00Z", "voltage": "33100" } ] } ]
            """);

        var report = await ImportAsync("""
            [ { "assetId": 1, "name": "Ashbury T1", "region": "York", "health": "Poor",
                "voltageReadings": [
                  { "timestamp": "2026-09-27T00:00:00Z", "voltage": "33000" },
                  { "timestamp": "2026-09-27T01:00:00Z", "voltage": "33200" },
                  { "timestamp": "2026-09-27T02:00:00Z", "voltage": "33300" } ] } ]
            """);

        Assert.Equal((0, 1, 0), (report.Transformers.Inserted, report.Transformers.Updated, report.Transformers.Unchanged));
        Assert.Equal((1, 1, 1), (report.Readings.Inserted, report.Readings.Updated, report.Readings.Unchanged));

        await using var db = PostgresContainer.CreateDbContext(connectionString);
        var transformer = Assert.Single(await db.PowerTransformers.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Equal(TransformerHealth.Poor, transformer.Health);
        Assert.Equal(
            [(1, Hour0, 33000f), (1, Hour0.AddHours(1), 33200f), (1, Hour0.AddHours(2), 33300f)],
            await ReadingsAsync(db));
    }

    /// <summary>
    /// A file that breaks off in the middle (e.g. an interrupted copy): the import does not end with an exception;
    /// the complete record before the break, still unsaved in the open batch, is saved, and the report says why
    /// the import stopped.
    /// </summary>
    [Fact]
    public async Task Import_TruncatedFile_SavesTheRecordsBeforeTheBreakAndReportsIt()
    {
        var report = await ImportAsync("""
            [ { "assetId": 1, "name": "Ashbury T1", "region": "York", "health": "Good",
                "voltageReadings": [ { "timestamp": "2026-09-27T00:00:00Z", "voltage": "33000" } ] },
              { "assetId": 2, "name": "Belgate T2", "region": "York", "health": "Good",
                "voltageReadings": [ { "timestamp": "2026-09-27T00:00:00Z", "volt
            """);

        Assert.StartsWith("the file is not a valid JSON array of transformers (stopped after record 1)", report.FileError);
        Assert.Equal(1, report.Transformers.Read);

        await using var db = PostgresContainer.CreateDbContext(connectionString);
        Assert.Equal([(1, Hour0, 33000f)], await ReadingsAsync(db));
    }

    private async Task<ImportReport> ImportAsync(string json, ImportBatchLimits? batchLimits = null)
    {
        var path = Path.GetTempFileName();
        files.Add(path);
        await File.WriteAllTextAsync(path, json, TestContext.Current.CancellationToken);

        await using var db = PostgresContainer.CreateDbContext(connectionString);
        var importer = new TransformerImporter(db, new TransformerWriter(db), new ReadingBulkWriter(db))
        {
            BatchLimits = batchLimits ?? ImportBatchLimits.Default,
        };
        return await importer.ImportAsync(path, TestContext.Current.CancellationToken);
    }

    /// <summary>All readings as (transformer asset id, timestamp, voltage), in key order.</summary>
    private static async Task<List<(int, DateTime, float)>> ReadingsAsync(Ptm.Api.Data.AppDbContext db)
    {
        var rows = await db.VoltageReadings
            .Join(db.PowerTransformers, r => r.TransformerId, t => t.Id, (r, t) => new { t.AssetId, r.Timestamp, r.Voltage })
            .OrderBy(r => r.AssetId).ThenBy(r => r.Timestamp)
            .ToListAsync(TestContext.Current.CancellationToken);
        return rows.Select(r => (r.AssetId, r.Timestamp, r.Voltage)).ToList();
    }
}
