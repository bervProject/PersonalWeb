using System.Globalization;
using System.Text.Json;

namespace PersonalWeb.Migrator;

public static class ParseDate
{
    /// <summary>
    /// Normalizes a Parse date value to a UTC instant. Accepts <c>{"__type":"Date","iso":"..."}</c>,
    /// a plain ISO 8601 string, or null/missing. Values without an offset are treated as UTC.
    /// </summary>
    /// <exception cref="FormatException">The value is present but is not a recognized date shape.</exception>
    public static DateTimeOffset? Normalize(JsonElement? value)
    {
        if (value is null)
        {
            return null;
        }

        var element = value.Value;
        switch (element.ValueKind)
        {
            case JsonValueKind.Undefined:
            case JsonValueKind.Null:
                return null;

            case JsonValueKind.String:
                return ParseIso(element.GetString());

            case JsonValueKind.Object:
                if (element.TryGetProperty("iso", out var iso) && iso.ValueKind == JsonValueKind.String)
                {
                    return ParseIso(iso.GetString());
                }

                if (element.TryGetProperty("iso", out iso) && iso.ValueKind == JsonValueKind.Null)
                {
                    return null;
                }

                throw new FormatException("Parse date object has no 'iso' string.");

            default:
                throw new FormatException($"Unsupported Parse date value kind '{element.ValueKind}'.");
        }
    }

    private static DateTimeOffset? ParseIso(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        if (!DateTimeOffset.TryParse(
                text,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var parsed))
        {
            throw new FormatException("Value is not a valid ISO 8601 date.");
        }

        return parsed.ToUniversalTime();
    }
}
