namespace Ptm.Api.Import.Reporting;

/// <summary>Counts what the import did, and why records were skipped or fixed.</summary>
public class ImportReport
{
    public ImportCounts Transformers { get; } = new();
    public ImportCounts Readings { get; } = new();

    /// <summary>Set when the file itself is broken; the counts then cover what was read before the break.</summary>
    public string? FileError { get; set; }

    public void Print(TextWriter output)
    {
        output.WriteLine(FileError is null
            ? "Import finished."
            : $"Import stopped: {FileError}\nRecords before that point were saved. Fix the file and run the import again.");
        Transformers.Print(output, "Transformers");
        Readings.Print(output, "Voltage readings");
    }
}
