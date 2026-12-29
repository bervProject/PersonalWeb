using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace PersonalWeb.Admin.Auth;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        // The login form is a static SSR form post without an antiforgery token; SameSite=Lax cookies and
        // the credential check protect it. Logout only ends the caller's own session.
        app.MapPost("/auth/login", LoginAsync).AllowAnonymous().DisableAntiforgery();
        app.MapPost("/auth/logout", LogoutAsync).RequireAuthorization().DisableAntiforgery();
        return app;
    }

    public static async Task<IResult> LoginAsync(HttpContext context, ISupabaseAuthClient auth)
    {
        var form = await context.Request.ReadFormAsync(context.RequestAborted);
        var email = form["email"].ToString().Trim();
        var password = form["password"].ToString();
        var returnUrl = SafeReturnUrl(form["returnUrl"].ToString());

        if (email.Length == 0 || password.Length == 0)
        {
            return Results.Redirect(LoginUrl(returnUrl, error: true));
        }

        var user = await auth.SignInWithPasswordAsync(email, password, context.RequestAborted);
        if (user is null)
        {
            return Results.Redirect(LoginUrl(returnUrl, error: true));
        }

        var identity = new ClaimsIdentity(
            BuildClaims(user),
            CookieAuthenticationDefaults.AuthenticationScheme,
            AuthClaims.Email,
            AuthClaims.Role);

        await context.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = false });

        return Results.LocalRedirect(returnUrl);
    }

    public static async Task LogoutAsync(HttpContext context)
    {
        await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        context.Response.Redirect("/login");
    }

    public static IEnumerable<Claim> BuildClaims(AuthenticatedUser user)
    {
        yield return new Claim(AuthClaims.Subject, user.Id);
        yield return new Claim(AuthClaims.Email, user.Email);
        if (!string.IsNullOrWhiteSpace(user.Role))
        {
            yield return new Claim(AuthClaims.Role, user.Role);
        }
    }

    private static string LoginUrl(string returnUrl, bool error)
    {
        var url = "/login?error=1";
        return returnUrl == "/" ? url : $"{url}&ReturnUrl={Uri.EscapeDataString(returnUrl)}";
    }

    /// <summary>Only local, absolute-path URLs are allowed, to prevent open redirects.</summary>
    private static string SafeReturnUrl(string? url) =>
        !string.IsNullOrEmpty(url) && url[0] == '/' && !(url.Length > 1 && (url[1] == '/' || url[1] == '\\'))
            ? url
            : "/";
}
