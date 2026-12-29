using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using PersonalWeb.Data.Options;

namespace PersonalWeb.Admin.Auth;

public static class AdminAuthorization
{
    public const string PolicyName = "AdminOnly";
    public const string AdminRole = "admin";

    /// <summary>
    /// True when the role equals "admin" or the email matches an allow-list entry (case-insensitive).
    /// </summary>
    public static bool IsAdmin(string? email, string? role, IEnumerable<string>? allowedEmails)
    {
        if (string.Equals(role?.Trim(), AdminRole, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(email) || allowedEmails is null)
        {
            return false;
        }

        var normalized = email.Trim();
        return allowedEmails.Any(a => !string.IsNullOrWhiteSpace(a)
            && string.Equals(a.Trim(), normalized, StringComparison.OrdinalIgnoreCase));
    }
}

public sealed class AdminRequirement : IAuthorizationRequirement;

public sealed class AdminRequirementHandler(IOptionsMonitor<AdminOptions> options)
    : AuthorizationHandler<AdminRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, AdminRequirement requirement)
    {
        var user = context.User;
        if (user.Identity?.IsAuthenticated == true)
        {
            var email = user.FindFirst(AuthClaims.Email)?.Value;
            var role = user.FindFirst(AuthClaims.Role)?.Value;
            if (AdminAuthorization.IsAdmin(email, role, options.CurrentValue.AllowedEmails))
            {
                context.Succeed(requirement);
            }
        }

        return Task.CompletedTask;
    }
}

public static class AuthClaims
{
    public const string Subject = "sub";
    public const string Email = "email";
    public const string Role = "role";
}
