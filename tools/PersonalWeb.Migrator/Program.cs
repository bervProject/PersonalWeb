using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PersonalWeb.Data.Models;
using PersonalWeb.Data.Options;
using PersonalWeb.Data.Repositories;
using PersonalWeb.Migrator;

const string Usage = """
    Usage:
      PersonalWeb.Migrator schema  [--out back4app-schema.json]
      PersonalWeb.Migrator migrate [--dry-run] [--classes Blog,Contact,...] [--batch-size 100]

    Configuration (user-secrets or environment variables):
      Back4App:ApplicationId, Back4App:RestApiKey, Back4App:BaseUrl (optional)
      Supabase:Url, Supabase:ServiceRoleKey (not needed for --dry-run)
    """;

if (args.Length == 0 || args[0] is "-h" or "--help")
{
    Console.WriteLine(Usage);
    return args.Length == 0 ? 2 : 0;
}

var command = args[0];
if (command is not ("schema" or "migrate"))
{
    Console.Error.WriteLine($"Unknown command '{command}'.");
    Console.Error.WriteLine(Usage);
    return 2;
}

if (!TryParseOptions(args.Skip(1).ToArray(), out var cli, out var parseError))
{
    Console.Error.WriteLine(parseError);
    Console.Error.WriteLine(Usage);
    return 2;
}

var configuration = new ConfigurationBuilder()
    .AddUserSecrets<Program>(optional: true)
    .AddEnvironmentVariables()
    .Build();

var back4App = configuration.GetSection("Back4App").Get<Back4AppOptions>() ?? new Back4AppOptions();
var missing = new List<string>();
if (string.IsNullOrWhiteSpace(back4App.ApplicationId)) missing.Add("Back4App:ApplicationId");
if (string.IsNullOrWhiteSpace(back4App.RestApiKey)) missing.Add("Back4App:RestApiKey");

var supabase = configuration.GetSection(SupabaseOptions.SectionName).Get<SupabaseOptions>() ?? new SupabaseOptions();
var needsSupabase = command == "migrate" && !cli.DryRun;
if (needsSupabase)
{
    if (string.IsNullOrWhiteSpace(supabase.Url)) missing.Add("Supabase:Url");
    if (string.IsNullOrWhiteSpace(supabase.ServiceRoleKey)) missing.Add("Supabase:ServiceRoleKey");
}

if (missing.Count > 0)
{
    // Names only; values are never printed.
    Console.Error.WriteLine("Missing configuration: " + string.Join(", ", missing));
    return 2;
}

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
var parse = new HttpParseClient(http, back4App);

try
{
    if (command == "schema")
    {
        using var schema = await parse.GetSchemasAsync(cts.Token);
        var path = cli.Out ?? "back4app-schema.json";
        await File.WriteAllTextAsync(
            path,
            System.Text.Json.JsonSerializer.Serialize(schema.RootElement, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }),
            cts.Token);
        Console.WriteLine($"Schema written to {path}");
        return 0;
    }

    ServiceProvider? provider = null;
    if (needsSupabase)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IOptions<SupabaseOptions>>(Options.Create(supabase));
        services.AddSupabaseData();
        provider = services.BuildServiceProvider();
    }

    using (provider)
    {
        var runner = MigrationRunner.Create(
            parse,
            type => provider is not null ? provider.GetRequiredService(type) : NoOpUpserter.For(type),
            cli.BatchSize);

        var classes = cli.Classes ?? runner.KnownClasses;
        var reports = await runner.RunAsync(classes, cli.DryRun, cts.Token);

        Console.WriteLine(cli.DryRun ? "Dry run: nothing was written." : "Migration finished.");
        foreach (var r in reports)
        {
            Console.WriteLine($"{r.Class,-14} fetched={r.Fetched} written={r.Written} failed={r.Failed}");
            foreach (var w in r.Warnings ?? []) Console.WriteLine($"  warning: {w}");
            foreach (var e in r.Errors) Console.Error.WriteLine($"  error: {e}");
        }

        return reports.Any(r => r.Failed > 0) ? 1 : 0;
    }
}
catch (OperationCanceledException)
{
    Console.Error.WriteLine("Cancelled.");
    return 130;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"{ex.GetType().Name}: {ex.Message}");
    if (ex.StackTrace is { } trace)
    {
        Console.Error.WriteLine(trace);
    }

    return 1;
}

static bool TryParseOptions(string[] args, out CliOptions options, out string? error)
{
    options = new CliOptions();
    error = null;
    for (var i = 0; i < args.Length; i++)
    {
        switch (args[i])
        {
            case "--dry-run":
                options = options with { DryRun = true };
                break;
            case "--out" when i + 1 < args.Length:
                options = options with { Out = args[++i] };
                break;
            case "--classes" when i + 1 < args.Length:
                options = options with
                {
                    Classes = args[++i].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
                };
                break;
            case "--batch-size" when i + 1 < args.Length:
                if (!int.TryParse(args[++i], out var size) || size <= 0)
                {
                    error = "--batch-size must be a positive integer.";
                    return false;
                }

                options = options with { BatchSize = size };
                break;
            default:
                error = $"Unknown or incomplete option '{args[i]}'.";
                return false;
        }
    }

    return true;
}

internal sealed record CliOptions(
    bool DryRun = false,
    string? Out = null,
    string[]? Classes = null,
    int BatchSize = MigrationRunner.DefaultBatchSize);

/// <summary>Upserter used for dry runs. The runner never calls it, but it is required for construction.</summary>
internal sealed class NoOpUpserter<T> : IContentUpserter<T> where T : ContentModel
{
    public Task UpsertByLegacyIdAsync(T item, CancellationToken ct = default) => Task.CompletedTask;
}

internal static class NoOpUpserter
{
    public static object For(Type upserterType) =>
        Activator.CreateInstance(typeof(NoOpUpserter<>).MakeGenericType(upserterType.GetGenericArguments()[0]))!;
}
