namespace Ptm.Api.Import.Parsing;

/// <summary>The reasons shown in the import report. Kept in one place so code and tests use the same texts.</summary>
public static class ReportReasons
{
    // Transformers: skipped
    public const string NotAnObject = "record is not a JSON object";
    public const string InvalidAssetId = "missing or invalid assetId";
    public const string MissingName = "missing name";
    public const string InvalidHealth = "missing or unknown health";
    public const string DuplicateIdentical = "duplicate assetId (identical record)";
    public const string DuplicateDifferent = "duplicate assetId (different values, first kept)";

    // Transformers: fixed
    public const string NameTrimmed = "name: whitespace trimmed";
    public const string HealthNormalized = "health: case or whitespace normalized";
    public const string RegionTrimmed = "region: whitespace trimmed";

    // Transformers: notes
    public const string RegionMissing = "region missing (stored as unknown)";
    public const string ReadingsNotAList = "voltageReadings missing or not a list";
    public const string NoReadings = "transformer without readings";

    // Readings: skipped
    public const string TransformerSkipped = "transformer skipped";
    public const string ReadingNotAnObject = "reading is not a JSON object";
    public const string InvalidTimestamp = "missing or invalid timestamp";
    public const string VoltageNull = "voltage missing or null";
    public const string VoltageEmpty = "voltage empty";
    public const string VoltageNotANumber = "voltage not a number (e.g. N/A, ERR)";
    public const string VoltageUnexpectedType = "voltage of unexpected type";
    public const string VoltageOutOfRange = "voltage outside plausible range";
    public const string DuplicateSameVoltage = "duplicate timestamp, same voltage (one kept)";
    public const string DuplicateDifferentVoltage = "duplicate timestamp, different voltages (all skipped)";
}
