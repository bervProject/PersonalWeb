using System.Security.Claims;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using PersonalWeb.Admin.Auth;
using PersonalWeb.Data.Options;

namespace PersonalWeb.Admin.Tests;

public sealed record AuthCase(string? Email, string? Role, string?[] AllowList);

public static class AuthCaseArbitrary
{
    private static readonly string?[] Emails =
    [
        null, "", "  ", "a@x.test", "A@X.TEST", " a@x.test ", "b@x.test", "B@x.test", "c@y.test", "admin@x.test",
    ];

    private static readonly string?[] Roles =
        [null, "", "admin", "ADMIN", " Admin ", "user", "administrator", "adm"];

    public static Arbitrary<AuthCase> AuthCase() =>
        Gen.Elements(Emails)
            .ListOf()
            .Select(list => list.ToArray())
            .SelectMany(allow => Gen.Elements(Emails)
                .SelectMany(email => Gen.Elements(Roles)
                    .Select(role => new AuthCase(email, role, allow))))
            .ToArbitrary();
}

/// <summary>Stub options monitor so the handler is exercised with real option values.</summary>
internal sealed class StubOptionsMonitor(AdminOptions value) : IOptionsMonitor<AdminOptions>
{
    public AdminOptions CurrentValue => value;
    public AdminOptions Get(string? name) => value;
    public IDisposable? OnChange(Action<AdminOptions, string?> listener) => null;
}

public class AdminAuthorizationPropertyTests
{
    // Independent oracle: admin iff role is "admin" (trimmed, case-insensitive) or email is in the allow-list.
    private static bool Expected(AuthCase c)
    {
        if (string.Equals(c.Role?.Trim(), "admin", StringComparison.OrdinalIgnoreCase)) return true;
        if (string.IsNullOrWhiteSpace(c.Email)) return false;
        var e = c.Email.Trim().ToLowerInvariant();
        return c.AllowList.Any(a => !string.IsNullOrWhiteSpace(a) && a.Trim().ToLowerInvariant() == e);
    }

    private static bool HandlerSucceeds(AuthCase c, bool authenticated)
    {
        var claims = new List<Claim>();
        if (c.Email is not null) claims.Add(new Claim(AuthClaims.Email, c.Email));
        if (c.Role is not null) claims.Add(new Claim(AuthClaims.Role, c.Role));
        var identity = new ClaimsIdentity(claims, authenticated ? "test" : null);
        var user = new ClaimsPrincipal(identity);

        var options = new AdminOptions { AllowedEmails = c.AllowList.Select(a => a!).ToArray() };
        var handler = new AdminRequirementHandler(new StubOptionsMonitor(options));
        var requirement = new AdminRequirement();
        var ctx = new AuthorizationHandlerContext([requirement], user, null);

        handler.HandleAsync(ctx).GetAwaiter().GetResult();
        return ctx.HasSucceeded;
    }

    // Feature: supabase-reset, Property 2: Admin authorization is exactly the allow-list or admin role
    // **Validates: Requirements 5.4**
    [Property(MaxTest = 200, Arbitrary = [typeof(AuthCaseArbitrary)])]
    public bool IsAdmin_is_true_exactly_for_admin_role_or_allow_listed_email(AuthCase c) =>
        AdminAuthorization.IsAdmin(c.Email, c.Role, c.AllowList.Where(a => a is not null).Select(a => a!))
        == Expected(c);

    // Feature: supabase-reset, Property 2: Admin authorization is exactly the allow-list or admin role
    // **Validates: Requirements 5.4**
    [Property(MaxTest = 200, Arbitrary = [typeof(AuthCaseArbitrary)])]
    public bool Handler_succeeds_exactly_for_authenticated_admins(AuthCase c)
    {
        var allow = new AuthCase(c.Email, c.Role, c.AllowList.Where(a => a is not null).ToArray());
        return HandlerSucceeds(allow, authenticated: true) == Expected(allow)
            && !HandlerSucceeds(allow, authenticated: false);
    }

    [Fact]
    public void IsAdmin_is_false_when_allow_list_is_null_and_role_is_not_admin()
    {
        Assert.False(AdminAuthorization.IsAdmin("a@x.test", "user", null));
    }
}
