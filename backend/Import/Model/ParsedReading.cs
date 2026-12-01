namespace Ptm.Api.Import.Model;

/// <summary>A validated voltage reading from the source file.</summary>
public readonly record struct ParsedReading(DateTime Timestamp, float Voltage);
