using System.Text.Json;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using PersonalWeb.Data.Models;
using PersonalWeb.Data.Repositories;
using PersonalWeb.Migrator.Mappers;
namespace PersonalWeb.Migrator.Tests;

public class MigrationIdempotenceProperties
{
    private sealed class FakeParseClient(IReadOnlyList<JsonElement> records) : IParseClient
    {
        public Task<JsonDocument> GetSchemasAsync(CancellationToken ct) => throw new NotSupportedException();

        public Task<IReadOnlyList<JsonElement>> GetPageAsync(string className, int skip, int limit, CancellationToken ct)
        {
            IReadOnlyList<JsonElement> page = className == "Blog"
                ? records.Skip(skip).Take(limit).ToList()
                : [];
            return Task.FromResult(page);
        }
    }

    public static Arbitrary<(int Count, int BatchSize, int Repeats)> InputArb() =>
        Gen.Zip(Gen.Zip(Gen.Choose(0, 40), Gen.Choose(1, 15)), Gen.Choose(2, 4))
            .Select(t => (t.Item1.Item1, t.Item1.Item2, t.Item2))
            .ToArbitrary();

    private static async Task<List<(Guid Id, string? LegacyId, string Title, string Link, string? Description)>> Snapshot(
        InMemoryContentRepository<Blog> repo) =>
        (await repo.ListAsync())
            .Select(b => (b.Id, b.LegacyObjectId, b.Title, b.Link, b.Description))
            .OrderBy(x => x.LegacyObjectId, StringComparer.Ordinal)
            .ToList();

    /// Feature: supabase-reset, Property 6: Migration is idempotent
    /// **Validates: Requirements 8.3**
    [Property(MaxTest = 100)]
    public Property RunningMigrationRepeatedlyYieldsSameStoreAsRunningOnce() =>
        Prop.ForAll(InputArb(), t =>
        {
            var records = Enumerable.Range(0, t.Count)
                .Select(i => JsonSerializer.SerializeToElement(new
                {
                    objectId = $"obj{i}",
                    title = $"Title {i}",
                    link = $"https://example.com/{i}",
                    description = i % 2 == 0 ? $"Description {i}" : null,
                }))
                .ToList();

            var repo = new InMemoryContentRepository<Blog>();
            var runner = new MigrationRunner(
                new FakeParseClient(records),
                [new ClassMigration<Blog>(new BlogMapper(), repo)],
                t.BatchSize);

            runner.RunAsync(["Blog"], dryRun: false, CancellationToken.None).GetAwaiter().GetResult();
            var afterFirst = Snapshot(repo).GetAwaiter().GetResult();

            var reports = new List<MigrationReport>();
            for (var i = 1; i < t.Repeats; i++)
            {
                reports.AddRange(runner.RunAsync(["Blog"], dryRun: false, CancellationToken.None).GetAwaiter().GetResult());
            }

            var afterRepeats = Snapshot(repo).GetAwaiter().GetResult();

            return afterFirst.Count == t.Count
                && afterFirst.SequenceEqual(afterRepeats)
                && reports.All(r => r.Failed == 0);
        });
}
