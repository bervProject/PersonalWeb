using Ganss.Xss;

namespace PersonalWeb.Data.Services;

/// <summary>
/// Removes active content (script elements, on* attributes, javascript: URLs) from HTML
/// while keeping basic formatting and links.
/// </summary>
public interface IHtmlSanitizerService
{
    string Sanitize(string? html);
}

public sealed class HtmlSanitizerService : IHtmlSanitizerService
{
    public string Sanitize(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return string.Empty;
        }

        // HtmlSanitizer instances are not safe for concurrent use, so create one per call.
        var sanitizer = new HtmlSanitizer();
        sanitizer.AllowedSchemes.Clear();
        sanitizer.AllowedSchemes.Add("http");
        sanitizer.AllowedSchemes.Add("https");
        sanitizer.AllowedSchemes.Add("mailto");
        return sanitizer.Sanitize(html);
    }
}
