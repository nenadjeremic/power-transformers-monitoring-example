namespace csharp_ptm.Import;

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

public class ImportCounts
{
    public int Read { get; set; }
    public int Inserted { get; set; }
    public int Updated { get; set; }
    public int Unchanged { get; set; }
    public Dictionary<string, int> Skipped { get; } = [];
    public Dictionary<string, int> Fixed { get; } = [];
    public Dictionary<string, int> Notes { get; } = [];

    public void Skip(string reason, int count = 1) => Add(Skipped, reason, count);
    public void Fix(string reason) => Add(Fixed, reason, 1);
    public void Note(string reason) => Add(Notes, reason, 1);

    private static void Add(Dictionary<string, int> counts, string reason, int count)
    {
        if (count > 0)
        {
            counts[reason] = counts.GetValueOrDefault(reason) + count;
        }
    }

    public void Print(TextWriter output, string title)
    {
        output.WriteLine($"  {title}");
        output.WriteLine($"    Read:       {Read,9:N0}");
        output.WriteLine($"    Inserted:   {Inserted,9:N0}");
        output.WriteLine($"    Updated:    {Updated,9:N0}");
        output.WriteLine($"    Unchanged:  {Unchanged,9:N0}");
        PrintGroup(output, "Skipped", Skipped);
        PrintGroup(output, "Fixed", Fixed);
        PrintGroup(output, "Notes", Notes);
    }

    private static void PrintGroup(TextWriter output, string title, Dictionary<string, int> counts)
    {
        if (counts.Count == 0)
        {
            return;
        }

        output.WriteLine($"    {title + ":",-11} {counts.Values.Sum(),9:N0}");
        foreach (var (reason, count) in counts.OrderByDescending(c => c.Value))
        {
            output.WriteLine($"      {count,9:N0}  {reason}");
        }
    }
}
