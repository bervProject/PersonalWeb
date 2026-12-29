using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using PersonalWeb.Admin.Auth;
using MudBlazor.Services;
using PersonalWeb.Admin.Components;
using PersonalWeb.Data.Options;
using PersonalWeb.Data.Repositories;
using PersonalWeb.Data.Models;
using PersonalWeb.Data.Services;
using FluentValidation;

var builder = WebApplication.CreateBuilder(args);

// Fail startup when a required key is missing. Messages name the key only, never its value.
builder.Services.AddOptions<SupabaseOptions>()
    .Bind(builder.Configuration.GetSection(SupabaseOptions.SectionName))
    .Validate(o => !string.IsNullOrWhiteSpace(o.Url), "Supabase:Url is required")
    .Validate(o => !string.IsNullOrWhiteSpace(o.ServiceRoleKey), "Supabase:ServiceRoleKey is required")
    .Validate(o => !string.IsNullOrWhiteSpace(o.AnonKey), "Supabase:AnonKey is required")
    .ValidateOnStart();

builder.Services.AddOptions<AdminOptions>()
    .Bind(builder.Configuration.GetSection(AdminOptions.SectionName));

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddMudServices();
builder.Services.AddSupabaseData();
builder.Services.AddSingleton<IHtmlSanitizerService, HtmlSanitizerService>();
foreach (var validator in typeof(ContentModel).Assembly.GetTypes()
    .Where(t => t is { IsAbstract: false, IsClass: true } && t.BaseType is { IsGenericType: true } b
        && b.GetGenericTypeDefinition() == typeof(AbstractValidator<>)))
{
    builder.Services.AddSingleton(typeof(IValidator<>).MakeGenericType(validator.BaseType!.GetGenericArguments()[0]), validator);
}
builder.Services.AddHealthChecks();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.Cookie.Name = "pw.admin";
        o.Cookie.HttpOnly = true;
        o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.ExpireTimeSpan = TimeSpan.FromHours(8);
        o.SlidingExpiration = true;
        o.LoginPath = "/login";
        o.AccessDeniedPath = "/access-denied";
    });
builder.Services.AddAuthorization(o =>
    o.AddPolicy(AdminAuthorization.PolicyName, p => p.AddRequirements(new AdminRequirement())));
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddSingleton<IAuthorizationHandler, AdminRequirementHandler>();
builder.Services.AddHttpClient<ISupabaseAuthClient, SupabaseAuthClient>();

// The Elastic Beanstalk load balancer terminates TLS and forwards the original scheme and client address.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

var app = builder.Build();

app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapHealthChecks("/healthz").AllowAnonymous();
app.MapAuthEndpoints();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .RequireAuthorization(AdminAuthorization.PolicyName);

app.Run();

public partial class Program { }
