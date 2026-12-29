using FluentValidation;

namespace PersonalWeb.Data.Validators;

public static class UrlRules
{
    /// <summary>True when the value is an absolute http or https URL.</summary>
    public static bool IsHttpUrl(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && !string.IsNullOrEmpty(uri.Host);

    /// <summary>Empty or null is allowed; otherwise must be an absolute http/https URL.</summary>
    public static bool IsEmptyOrHttpUrl(string? value) =>
        string.IsNullOrWhiteSpace(value) || IsHttpUrl(value);

    public static IRuleBuilderOptions<T, string?> OptionalHttpUrl<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(IsEmptyOrHttpUrl).WithMessage("'{PropertyName}' must be empty or an absolute http/https URL.");

    public static IRuleBuilderOptions<T, string?> RequiredHttpUrl<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(IsHttpUrl).WithMessage("'{PropertyName}' must be an absolute http/https URL.");
}
