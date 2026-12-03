namespace Ptm.Api.Import.Reporting;

/// <summary>
/// Counts for one kind of record (transformers or readings), with reasons, added up over all batches.
/// <c>long</c>, because production data (100,000 transformers × years of hourly readings) exceeds int.MaxValue readings.
/// </summary>
public class ImportCounts
{
    public long Read { get; set; }
    public long Inserted { get; set; }
    public long Updated { get; set; }
    public long Unchanged { get; set; }
    public Dictionary<string, long> Skipped { get; } = [];
    public Dictionary<string, long> Fixed { get; } = [];
    public Dictionary<string, long> Notes { get; } = [];

    public void Skip(string reason, long count = 1) => Add(Skipped, reason, count);
    public void Fix(string reason) => Add(Fixed, reason, 1);
    public void Note(string reason) => Add(Notes, reason, 1);

    private static void Add(Dictionary<string, long> counts, string reason, long count)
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

    private static void PrintGroup(TextWriter output, string title, Dictionary<string, long> counts)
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
