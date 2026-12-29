using System.Text.Json;

namespace PersonalWeb.Migrator;

public sealed class Back4AppOptions
{
    public string BaseUrl { get; set; } = "https://parseapi.back4app.com";

    public string ApplicationId { get; set; } = "";

    public string RestApiKey { get; set; } = "";
}

/// <summary>Parse REST client. Retries HTTP failures up to three times with exponential backoff.</summary>
public sealed class HttpParseClient : IParseClient
{
    public const int MaxRetries = 3;

    private readonly HttpClient _http;
    private readonly Back4AppOptions _options;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;

    public HttpParseClient(HttpClient http, Back4AppOptions options, Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _delay = delay ?? Task.Delay;
        if (string.IsNullOrWhiteSpace(options.ApplicationId))
        {
            throw new ArgumentException("Back4App:ApplicationId is required.", nameof(options));
        }

        if (string.IsNullOrWhiteSpace(options.RestApiKey))
        {
            throw new ArgumentException("Back4App:RestApiKey is required.", nameof(options));
        }
    }

    public async Task<JsonDocument> GetSchemasAsync(CancellationToken ct)
    {
        var json = await GetStringAsync("schemas", ct).ConfigureAwait(false);
        return JsonDocument.Parse(json);
    }

    public async Task<IReadOnlyList<JsonElement>> GetPageAsync(string className, int skip, int limit, CancellationToken ct)
    {
        var path = $"classes/{Uri.EscapeDataString(className)}?order=createdAt&skip={skip}&limit={limit}";
        var json = await GetStringAsync(path, ct).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidDataException($"Parse response for '{className}' has no 'results' array.");
        }

        // Clone so elements outlive the disposed document.
        return results.EnumerateArray().Select(e => e.Clone()).ToList();
    }

    private async Task<string> GetStringAsync(string relativePath, CancellationToken ct)
    {
        var baseUrl = _options.BaseUrl.TrimEnd('/') + "/";
        var uri = new Uri(new Uri(baseUrl), relativePath);

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, uri);
                request.Headers.Add("X-Parse-Application-Id", _options.ApplicationId);
                request.Headers.Add("X-Parse-Master-Key", _options.RestApiKey);

                using var response = await _http.SendAsync(request, ct).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    // Service and URL only; headers and keys are never logged.
                    throw new HttpRequestException(
                        $"Back4App request failed: {(int)response.StatusCode} ({response.StatusCode}) GET {uri} (attempt {attempt + 1}/{MaxRetries + 1}).",
                        null,
                        response.StatusCode);
                }

                return await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            }
            catch (HttpRequestException) when (attempt < MaxRetries)
            {
                await _delay(TimeSpan.FromSeconds(Math.Pow(2, attempt)), ct).ConfigureAwait(false);
            }
        }
    }
}
