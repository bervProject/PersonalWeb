using System.Net;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PersonalWeb.Admin.Auth;

namespace PersonalWeb.Admin.Tests;

/// <summary>Fake Supabase Auth with an admin user, a non-admin user, and rejection for everything else.</summary>
internal sealed class MultiUserAuthHandler : HttpMessageHandler
{
    public const string AdminPassword = "admin-pass-1";
    public const string MemberPassword = "member-pass-2";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct);
        string? json = null;
        if (body.Contains(AdminPassword, StringComparison.Ordinal))
        {
            json = """{"user":{"id":"u-1","email":"admin@example.test","app_metadata":{"role":"admin"}}}""";
        }
        else if (body.Contains(MemberPassword, StringComparison.Ordinal))
        {
            json = """{"user":{"id":"u-2","email":"member@example.test","app_metadata":{}}}""";
        }

        return json is null
            ? new HttpResponseMessage(HttpStatusCode.BadRequest)
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }
}

internal sealed class StartupFactory(IDictionary<string, string?>? overrides = null) : WebApplicationFactory<Program>
{
    public const string Url = "http://127.0.0.1:1";
    public const string AnonKey = "secret-anon-key-4b1d";
    public const string ServiceRoleKey = "secret-service-role-key-9e8c";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            var values = new Dictionary<string, string?>
            {
                ["Supabase:Url"] = Url,
                ["Supabase:AnonKey"] = AnonKey,
                ["Supabase:ServiceRoleKey"] = ServiceRoleKey,
                ["Admin:AllowedEmails:0"] = "admin@example.test",
            };
            foreach (var (k, v) in overrides ?? new Dictionary<string, string?>())
            {
                values[k] = v;
            }

            config.AddInMemoryCollection(values);
        });
        builder.ConfigureTestServices(services =>
            services.AddHttpClient<ISupabaseAuthClient, SupabaseAuthClient>()
                .ConfigurePrimaryHttpMessageHandler(() => new MultiUserAuthHandler()));
    }
}

public sealed class StartupAndAuthIntegrationTests : IClassFixture<StartupAndAuthIntegrationTests.Fixture>
{
    public sealed class Fixture : IDisposable
    {
        internal StartupFactory Factory { get; } = new();
        public void Dispose() => Factory.Dispose();
    }

    private readonly Fixture _fixture;

    public StartupAndAuthIntegrationTests(Fixture fixture) => _fixture = fixture;

    private HttpClient NewClient() => _fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false,
        HandleCookies = true,
        BaseAddress = new Uri("https://localhost"),
    });

    private static string LocationOf(HttpResponseMessage r) =>
        r.Headers.Location!.IsAbsoluteUri ? r.Headers.Location.PathAndQuery : r.Headers.Location.OriginalString;

    private static FormUrlEncodedContent Credentials(string email, string password) => new(new Dictionary<string, string>
    {
        ["email"] = email,
        ["password"] = password,
    });

    private static async Task<HttpResponseMessage> SignInAsync(HttpClient client, string email, string password)
    {
        using var content = Credentials(email, password);
        return await client.PostAsync("/auth/login", content);
    }

    private static bool HasSessionCookie(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values) && values.Any(v => v.StartsWith("pw.admin=", StringComparison.Ordinal) && !v.Contains("expires=Thu, 01 Jan 1970", StringComparison.OrdinalIgnoreCase));

    // Requirements 5.1
    [Fact]
    public async Task UnauthenticatedRequestRedirectsToLogin()
    {
        var client = NewClient();
        using var response = await client.GetAsync("/");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/login", LocationOf(response));
    }

    // Requirements 5.2
    [Fact]
    public async Task SuccessfulSignInCreatesSessionAndRedirects()
    {
        var client = NewClient();
        using var response = await SignInAsync(client, "admin@example.test", MultiUserAuthHandler.AdminPassword);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", LocationOf(response));
        Assert.True(HasSessionCookie(response));

        using var home = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, home.StatusCode);
    }

    // Requirements 5.3
    [Theory]
    [InlineData("admin@example.test", "wrong-password")]
    [InlineData("nobody@example.test", "wrong-password")]
    [InlineData("", "")]
    public async Task RejectedCredentialsCreateNoSession(string email, string password)
    {
        var client = NewClient();
        using var response = await SignInAsync(client, email, password);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/login?error=1", LocationOf(response));
        Assert.False(HasSessionCookie(response));

        using var home = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.Redirect, home.StatusCode);
        Assert.StartsWith("/login", LocationOf(home));

        using var login = await client.GetAsync("/login?error=1");
        var html = await login.Content.ReadAsStringAsync();
        Assert.Contains("Invalid email or password.", html);
    }

    // Requirements 5.4
    [Fact]
    public async Task NonAdminUserIsDeniedWith403()
    {
        var client = NewClient();
        using var signIn = await SignInAsync(client, "member@example.test", MultiUserAuthHandler.MemberPassword);
        Assert.Equal(HttpStatusCode.Redirect, signIn.StatusCode);

        using var home = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.Redirect, home.StatusCode);
        var location = LocationOf(home);
        Assert.Contains("/access-denied", location);

        var target = location;
        using var denied = await client.GetAsync(target);
        Assert.True(denied.StatusCode == HttpStatusCode.Forbidden, $"{(int)denied.StatusCode}: {(await denied.Content.ReadAsStringAsync())[..Math.Min(1500, (await denied.Content.ReadAsStringAsync()).Length)]}");
    }

    // Requirements 5.5
    [Fact]
    public async Task SignOutEndsTheSession()
    {
        var client = NewClient();
        using var signIn = await SignInAsync(client, "admin@example.test", MultiUserAuthHandler.AdminPassword);
        Assert.True(HasSessionCookie(signIn));

        using var logout = await client.PostAsync("/auth/logout", new StringContent(""));
        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);
        Assert.StartsWith("/login", LocationOf(logout));
        Assert.False(HasSessionCookie(logout));

        using var home = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.Redirect, home.StatusCode);
        Assert.StartsWith("/login", LocationOf(home));
    }

    // Requirements 5.6
    [Fact]
    public async Task SessionCookieIsHttpOnlySecureAndSameSiteLax()
    {
        var client = NewClient();
        using var response = await SignInAsync(client, "admin@example.test", MultiUserAuthHandler.AdminPassword);

        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), v => v.StartsWith("pw.admin=", StringComparison.Ordinal));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
    }

    // Requirements 4.4
    [Fact]
    public async Task HealthCheckIsOkForAnonymousCallers()
    {
        var client = NewClient();
        using var response = await client.GetAsync("/healthz");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // Requirements 4.6
    [Theory]
    [InlineData("Supabase:Url")]
    [InlineData("Supabase:AnonKey")]
    [InlineData("Supabase:ServiceRoleKey")]
    public void MissingConfigurationKeyFailsStartupNamingOnlyThatKey(string missingKey)
    {
        using var factory = new StartupFactory(new Dictionary<string, string?> { [missingKey] = "" });

        var ex = Record.Exception(() => factory.CreateClient());

        Assert.NotNull(ex);
        var text = ex!.ToString();
        Assert.Contains(missingKey, text);
        foreach (var other in new[] { "Supabase:Url", "Supabase:AnonKey", "Supabase:ServiceRoleKey" }.Where(k => k != missingKey))
        {
            Assert.DoesNotContain($"{other} is required", text);
        }

        Assert.DoesNotContain(StartupFactory.AnonKey, text);
        Assert.DoesNotContain(StartupFactory.ServiceRoleKey, text);
    }
}
