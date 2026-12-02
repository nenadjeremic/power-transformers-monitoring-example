namespace Ptm.Api.Import.Reporting;

/// <summary>Counts what the import did, and why records were skipped or fixed.</summary>
public class ImportReport
{
    public ImportCounts Transformers { get; } = new();
    public ImportCounts Readings { get; } = new();

    public void Print(TextWriter output)
    {
        output.WriteLine("Import finished.");
        Transformers.Print(output, "Transformers");
        Readings.Print(output, "Voltage readings");
    }
}
