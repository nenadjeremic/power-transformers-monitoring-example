using System.Text.Json;

namespace Ptm.Api.Import.Parsing;

public static class JsonElementExtensions
{
    /// <summary>The property's value when it is a JSON string; null when it is missing or of another type.</summary>
    public static string? GetStringOrNull(this JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
