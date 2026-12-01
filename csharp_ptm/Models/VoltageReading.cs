namespace csharp_ptm.Models;

/// <summary>One hourly voltage measurement of a transformer.</summary>
public class VoltageReading
{
    public int TransformerId { get; set; }

    /// <summary>UTC.</summary>
    public DateTime Timestamp { get; set; }

    /// <summary>Volts. Stored as <c>real</c> (4 bytes): enough precision for sensor values like 34108.6.</summary>
    public float Voltage { get; set; }
}
