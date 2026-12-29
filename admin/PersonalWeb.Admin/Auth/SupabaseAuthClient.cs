using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using PersonalWeb.Data.Options;

namespace PersonalWeb.Admin.Auth;

public sealed record AuthenticatedUser(string Id, string Email, string? Role);

public interface ISupabaseAuthClient
{
    /// <summary>Returns the user on success, or null when credentials are rejected or Auth is unreachable.</summary>
    Task<AuthenticatedUser?> SignInWithPasswordAsync(string email, string password, CancellationToken ct = default);
}

/// <summary>
/// Calls Supabase Auth with the password grant using the anon key. Uses an injected HttpClient so tests can fake it.
/// </summary>
public sealed class SupabaseAuthClient(
    HttpClient http,
    IOptionsMonitor<SupabaseOptions> options,
    ILogger<SupabaseAuthClient> logger) : ISupabaseAuthClient
{
    public async Task<AuthenticatedUser?> SignInWithPasswordAsync(string email, string password, CancellationToken ct = default)
    {
        var o = options.CurrentValue;
        var url = $"{o.Url.TrimEnd('/')}/auth/v1/token?grant_type=password";
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = JsonContent.Create(new { email, password })
            };
            request.Headers.Add("apikey", o.AnonKey);

            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogInformation("Supabase Auth rejected sign-in with status {Status}", (int)response.StatusCode);
                return null;
            }

            using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            if (!doc.RootElement.TryGetProperty("user", out var user))
            {
                return null;
            }

            var id = user.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
            var userEmail = user.TryGetProperty("email", out var emailEl) ? emailEl.GetString() : null;
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(userEmail))
            {
                return null;
            }

            string? role = null;
            if (user.TryGetProperty("app_metadata", out var meta)
                && meta.ValueKind == JsonValueKind.Object
                && meta.TryGetProperty("role", out var roleEl)
                && roleEl.ValueKind == JsonValueKind.String)
            {
                role = roleEl.GetString();
            }

            return new AuthenticatedUser(id, userEmail, role);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            // Log the exception type only; messages could echo the request URL.
            logger.LogWarning("Supabase Auth request failed: {ExceptionType}", ex.GetType().Name);
            return null;
        }
    }
}
