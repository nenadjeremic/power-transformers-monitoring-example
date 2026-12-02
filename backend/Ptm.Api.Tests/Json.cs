using System.Text.Json;

namespace Ptm.Api.Tests;

/// <summary>Helpers for building JSON input in tests.</summary>
public static class Json
{
    /// <summary>Parses a JSON text into an element that stays valid after the document is disposed.</summary>
    public static JsonElement Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}
