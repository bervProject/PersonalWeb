using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using PersonalWeb.Data.Services;

namespace PersonalWeb.Admin.Tests;

/// <summary>Wrapper so the custom generator is only used for this test input.</summary>
public sealed record HostileHtml(string Value);

public static class HostileHtmlArbitrary
{
    private static readonly string[] Fragments =
    [
        "<script>alert(1)</script>",
        "<SCRIPT src=\"http://evil.test/x.js\"></SCRIPT>",
        "<script>",
        "<p onclick=\"alert(1)\">text</p>",
        "<img src=\"x\" onerror=\"alert(1)\">",
        "<div ONMOUSEOVER='x()'>hover</div>",
        "<a href=\"javascript:alert(1)\">link</a>",
        "<a href=\" JaVaScRiPt:alert(1)\">link</a>",
        "<a href=\"java&#x09;script:alert(1)\">link</a>",
        "<a href=\"https://example.com\">safe</a>",
        "<b>bold</b>",
        "<i>italic</i>",
        "<p>paragraph</p>",
        "<ul><li>item</li></ul>",
        "plain text & more",
        "<",
        ">",
        "\"'",
        "<svg onload=\"alert(1)\"></svg>",
        "<iframe src=\"javascript:alert(1)\"></iframe>",
    ];

    public static Arbitrary<HostileHtml> HostileHtml() =>
        Gen.Elements(Fragments)
            .ListOf()
            .Select(parts => new HostileHtml(string.Concat(parts)))
            .ToArbitrary();
}

public class HtmlSanitizationPropertyTests
{
    private readonly HtmlSanitizerService _sanitizer = new();

    // Feature: supabase-reset, Property 4: Announcement HTML sanitization removes active content
    // **Validates: Requirements 6.7**
    [Property(MaxTest = 200, Arbitrary = [typeof(HostileHtmlArbitrary)])]
    public bool Sanitized_html_has_no_active_content_and_is_idempotent(HostileHtml input)
    {
        var once = _sanitizer.Sanitize(input.Value);
        var twice = _sanitizer.Sanitize(once);

        var lower = once.ToLowerInvariant();
        var noScript = !lower.Contains("<script");
        var noJsUrl = !lower.Contains("javascript:");
        var noHandlers = !System.Text.RegularExpressions.Regex.IsMatch(
            lower, @"<[^>]*\son[a-z]+\s*=");

        return noScript && noJsUrl && noHandlers && once == twice;
    }

    [Fact]
    public void Keeps_basic_formatting_and_https_links()
    {
        var result = _sanitizer.Sanitize("<p><b>hi</b> <a href=\"https://example.com\">x</a><script>1</script></p>");

        Assert.Contains("<b>hi</b>", result);
        Assert.Contains("https://example.com", result);
        Assert.DoesNotContain("script", result, StringComparison.OrdinalIgnoreCase);
    }
}
