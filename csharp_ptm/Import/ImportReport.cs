namespace csharp_ptm.Import;

/// <summary>Counts what the import did, and why records were skipped or fixed.</summary>
public class ImportReport
{
    public int Read { get; set; }
    public int Inserted { get; set; }
    public int Updated { get; set; }
    public int Unchanged { get; set; }
    public Dictionary<string, int> Skipped { get; } = [];
    public Dictionary<string, int> Fixed { get; } = [];
    public Dictionary<string, int> Notes { get; } = [];

    public void Skip(string reason) => Add(Skipped, reason);
    public void Fix(string reason) => Add(Fixed, reason);
    public void Note(string reason) => Add(Notes, reason);

    private static void Add(Dictionary<string, int> counts, string reason) =>
        counts[reason] = counts.GetValueOrDefault(reason) + 1;

    public void Print(TextWriter output)
    {
        output.WriteLine("Import finished.");
        output.WriteLine($"  Transformers read:     {Read}");
        output.WriteLine($"  Inserted:              {Inserted}");
        output.WriteLine($"  Updated:               {Updated}");
        output.WriteLine($"  Unchanged:             {Unchanged}");
        PrintGroup(output, "Skipped", Skipped);
        PrintGroup(output, "Fixed", Fixed);
        PrintGroup(output, "Notes", Notes);
    }

    private static void PrintGroup(TextWriter output, string title, Dictionary<string, int> counts)
    {
        output.WriteLine($"  {title}: {counts.Values.Sum()}");
        foreach (var (reason, count) in counts.OrderByDescending(c => c.Value))
        {
            output.WriteLine($"    {count,6}  {reason}");
        }
    }
}
