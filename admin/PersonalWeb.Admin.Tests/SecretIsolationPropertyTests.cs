using System.Net;
using System.Net.Http.Headers;
using System.Text;
using FsCheck.Xunit;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PersonalWeb.Admin.Auth;

namespace PersonalWeb.Admin.Tests;

/// <summary>Fake Supabase Auth: accepts one fixed credential pair and returns an admin user.</summary>
internal sealed class FakeSupabaseAuthHandler : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct);
        if (body.Contains(SecretIsolationFactory.Password, StringComparison.Ordinal))
        {
            const string json = """{"user":{"id":"u-1","email":"admin@example.test","app_metadata":{"role":"admin"}}}""";
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
        }

        return new HttpResponseMessage(HttpStatusCode.BadRequest);
    }
}

internal sealed class SecretIsolationFactory : WebApplicationFactory<Program>
{
    public const string ServiceRoleKey = "fake-service-role-key-7f3a9c1d5e2b48a6";
    public const string Password = "correct-horse-battery";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Supabase:Url"] = "http://127.0.0.1:1",
            ["Supabase:AnonKey"] = "fake-anon-key",
            ["Supabase:ServiceRoleKey"] = ServiceRoleKey,
            ["Admin:AllowedEmails:0"] = "admin@example.test",
        }));
        builder.ConfigureTestServices(services =>
            services.AddHttpClient<ISupabaseAuthClient, SupabaseAuthClient>()
                .ConfigurePrimaryHttpMessageHandler(() => new FakeSupabaseAuthHandler()));
    }
}

public sealed class SecretIsolationPropertyTests
{
    private static readonly Lazy<SecretIsolationFactory> Factory = new(() => new SecretIsolationFactory());
    private static readonly Lazy<HttpClient> Anonymous = new(() => NewClient());
    private static readonly Lazy<HttpClient> Authenticated = new(() =>
    {
        var client = NewClient();
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["email"] = "admin@example.test",
            ["password"] = SecretIsolationFactory.Password,
        });
        using var response = client.PostAsync("/auth/login", content).GetAwaiter().GetResult();
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains(response.Headers, h => h.Key == "Set-Cookie");
        return client;
    });

    private static readonly string[] KnownPaths =
    [
        "/", "/login", "/healthz", "/access-denied", "/not-found", "/Error", "/auth/login", "/auth/logout",
        "/announcements", "/blogs", "/certifications", "/contacts", "/educations", "/experiences", "/researches",
        "/_framework/blazor.web.js", "/app.css", "/_blazor/negotiate",
    ];

    private static readonly HttpMethod[] Methods =
        [HttpMethod.Get, HttpMethod.Post, HttpMethod.Put, HttpMethod.Delete, HttpMethod.Head, HttpMethod.Options, HttpMethod.Patch];

    private static HttpClient NewClient() => Factory.Value.CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false,
        HandleCookies = true,
        BaseAddress = new Uri("https://localhost"),
    });

    // Feature: supabase-reset, Property 1: Service-role key is never sent to the browser
    // **Validates: Requirements 4.3**
    [Property(MaxTest = 100)]
    public bool ServiceRoleKeyNeverAppearsInResponses(int pathPick, string? extraSegment, byte methodPick, bool authenticated)
    {
        var basePath = KnownPaths[(pathPick & int.MaxValue) % KnownPaths.Length];
        // The test host rejects NUL and other control characters in paths; lone surrogates cannot be escaped.
        var segment = new string((extraSegment ?? "").Where(c => !char.IsControl(c) && !char.IsSurrogate(c)).ToArray());
        var path = segment.Length > 0 && (pathPick & 1) == 0
            ? $"{basePath.TrimEnd('/')}/{Uri.EscapeDataString(segment)}"
            : basePath;
        var method = Methods[methodPick % Methods.Length];
        var client = authenticated ? Authenticated.Value : Anonymous.Value;

        using var request = new HttpRequestMessage(method, path);
        if (method != HttpMethod.Get && method != HttpMethod.Head && method != HttpMethod.Options)
        {
            request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["email"] = "x@example.test",
                ["password"] = "wrong",
            });
        }

        using var response = client.SendAsync(request).GetAwaiter().GetResult();
        var key = SecretIsolationFactory.ServiceRoleKey;
        var encoded = Uri.EscapeDataString(key);

        var headers = string.Join('\n', response.Headers.Concat(response.Content.Headers)
            .Select(h => $"{h.Key}: {string.Join(',', h.Value)}"));
        var body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

        return !headers.Contains(key, StringComparison.OrdinalIgnoreCase)
            && !headers.Contains(encoded, StringComparison.OrdinalIgnoreCase)
            && !body.Contains(key, StringComparison.OrdinalIgnoreCase)
            && !body.Contains(encoded, StringComparison.OrdinalIgnoreCase);
    }
}
