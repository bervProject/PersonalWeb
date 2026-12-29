using PersonalWeb.Data.Models;
using PersonalWeb.Data.Repositories;
using PersonalWeb.Migrator.Mappers;

namespace PersonalWeb.Migrator;

public sealed record MigrationReport(
    string Class,
    int Fetched,
    int Written,
    int Failed,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string>? Warnings = null);

/// <summary>Migrates one Parse class. Type-erased so the runner can hold all seven classes.</summary>
public interface IClassMigration
{
    string ParseClass { get; }

    Task<MigrationReport> RunAsync(IParseClient client, int batchSize, bool dryRun, CancellationToken ct);
}

public sealed class ClassMigration<T> : IClassMigration where T : ContentModel
{
    private readonly IRecordMapper<T> _mapper;
    private readonly IContentUpserter<T> _upserter;

    public ClassMigration(IRecordMapper<T> mapper, IContentUpserter<T> upserter)
    {
        _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
        _upserter = upserter ?? throw new ArgumentNullException(nameof(upserter));
    }

    public string ParseClass => _mapper.ParseClass;

    public async Task<MigrationReport> RunAsync(IParseClient client, int batchSize, bool dryRun, CancellationToken ct)
    {
        var errors = new List<string>();
        var warnings = new List<string>();

        IReadOnlyList<System.Text.Json.JsonElement> records;
        try
        {
            records = await ParseFetcher.FetchAllAsync(client, ParseClass, batchSize, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            errors.Add($"{ParseClass}: fetch failed: {ex.GetType().Name}: {ex.Message}");
            return new MigrationReport(ParseClass, 0, 0, 1, errors, warnings);
        }

        var written = 0;
        var failed = 0;
        foreach (var record in records)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var model = _mapper.Map(record, warnings);
                if (!dryRun)
                {
                    await _upserter.UpsertByLegacyIdAsync(model, ct).ConfigureAwait(false);
                    written++;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                failed++;
                var message = $"{ParseClass} {Describe(record)}: {ex.GetType().Name}: {ex.Message}";
                for (var inner = ex.InnerException; inner is not null; inner = inner.InnerException)
                {
                    message += $" -> {inner.GetType().Name}: {inner.Message}";
                }

                errors.Add(message);
            }
        }

        return new MigrationReport(ParseClass, records.Count, written, failed, errors, warnings);
    }

    private static string Describe(System.Text.Json.JsonElement record) =>
        record.ValueKind == System.Text.Json.JsonValueKind.Object
        && record.TryGetProperty("objectId", out var id)
        && id.ValueKind == System.Text.Json.JsonValueKind.String
            ? id.GetString() ?? "(no objectId)"
            : "(no objectId)";
}

public sealed class MigrationRunner
{
    public const int DefaultBatchSize = 100;

    private readonly IParseClient _client;
    private readonly IReadOnlyDictionary<string, IClassMigration> _migrations;
    private readonly int _batchSize;

    public MigrationRunner(IParseClient client, IEnumerable<IClassMigration> migrations, int batchSize = DefaultBatchSize)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        ArgumentNullException.ThrowIfNull(migrations);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(batchSize, 0);
        _migrations = migrations.ToDictionary(m => m.ParseClass, StringComparer.OrdinalIgnoreCase);
        _batchSize = batchSize;
    }

    public IReadOnlyCollection<string> KnownClasses => _migrations.Values.Select(m => m.ParseClass).ToList();

    /// <summary>
    /// Runs each class in order. A failing class or record is reported and the run continues.
    /// With <paramref name="dryRun"/> nothing is written.
    /// </summary>
    public async Task<IReadOnlyList<MigrationReport>> RunAsync(IEnumerable<string> classes, bool dryRun, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(classes);
        var reports = new List<MigrationReport>();
        foreach (var name in classes)
        {
            ct.ThrowIfCancellationRequested();
            if (!_migrations.TryGetValue(name, out var migration))
            {
                reports.Add(new MigrationReport(name, 0, 0, 1, [$"{name}: unknown class."]));
                continue;
            }

            reports.Add(await migration.RunAsync(_client, _batchSize, dryRun, ct).ConfigureAwait(false));
        }

        return reports;
    }

    /// <summary>Creates the runner for all seven classes using the given upserter resolver.</summary>
    public static MigrationRunner Create(IParseClient client, Func<Type, object> upserterFor, int batchSize = DefaultBatchSize)
    {
        IClassMigration M<T>(IRecordMapper<T> mapper) where T : ContentModel =>
            new ClassMigration<T>(mapper, (IContentUpserter<T>)upserterFor(typeof(IContentUpserter<T>)));

        return new MigrationRunner(
            client,
            [
                M(new AnnouncementMapper()),
                M(new BlogMapper()),
                M(new CertificationMapper()),
                M(new ContactMapper()),
                M(new EducationMapper()),
                M(new ExperienceMapper()),
                M(new ResearchMapper()),
            ],
            batchSize);
    }
}
