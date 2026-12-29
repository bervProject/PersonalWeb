using System.Text.Json;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using PersonalWeb.Data.Models;
using PersonalWeb.Data.Repositories;
using PersonalWeb.Migrator.Mappers;
namespace PersonalWeb.Migrator.Tests;

public class FailureIsolationProperties
{
    private sealed class FakeClient(IReadOnlyList<JsonElement> records) : IParseClient
    {
        public Task<JsonDocument> GetSchemasAsync(CancellationToken ct) => throw new NotSupportedException();

        public Task<IReadOnlyList<JsonElement>> GetPageAsync(string className, int skip, int limit, CancellationToken ct)
        {
            IReadOnlyList<JsonElement> page = records.Skip(skip).Take(limit).ToList();
            return Task.FromResult(page);
        }
    }

    private sealed class FailingUpserter(ISet<string> failingIds) : IContentUpserter<Blog>
    {
        public List<string> Written { get; } = [];

        public Task UpsertByLegacyIdAsync(Blog item, CancellationToken ct = default)
        {
            if (failingIds.Contains(item.LegacyObjectId!))
            {
                throw new InvalidOperationException("simulated upsert failure");
            }

            Written.Add(item.LegacyObjectId!);
            return Task.CompletedTask;
        }
    }

    /// <summary>Per record: 0 = ok, 1 = upsert fails, 2 = mapping fails (no objectId).</summary>
    public static Arbitrary<int[]> OutcomesArb() =>
        Gen.Choose(0, 2).ArrayOf().Select(a => a.Take(60).ToArray()).ToArbitrary();

    /// Feature: supabase-reset, Property 10: A failing record does not stop the others
    /// **Validates: Requirements 8.9**
    [Property(MaxTest = 100)]
    public Property FailingRecordsDoNotStopTheOthers() =>
        Prop.ForAll(OutcomesArb(), outcomes =>
        {
            var records = new List<JsonElement>();
            var okIds = new List<string>();
            var upsertFailIds = new HashSet<string>();
            var mappingFailures = 0;
            for (var i = 0; i < outcomes.Length; i++)
            {
                var id = $"id{i}";
                if (outcomes[i] == 2)
                {
                    mappingFailures++;
                    records.Add(JsonDocument.Parse("{\"title\":\"t\"}").RootElement.Clone());
                    continue;
                }

                records.Add(JsonDocument.Parse($"{{\"objectId\":\"{id}\",\"title\":\"t\",\"link\":\"https://x.io\"}}").RootElement.Clone());
                if (outcomes[i] == 1)
                {
                    upsertFailIds.Add(id);
                }
                else
                {
                    okIds.Add(id);
                }
            }

            var upserter = new FailingUpserter(upsertFailIds);
            var runner = new MigrationRunner(
                new FakeClient(records),
                [new ClassMigration<Blog>(new BlogMapper(), upserter)],
                batchSize: 7);

            var report = runner.RunAsync(["Blog"], dryRun: false, CancellationToken.None).GetAwaiter().GetResult().Single();

            var expectedFailed = upsertFailIds.Count + mappingFailures;
            return upserter.Written.SequenceEqual(okIds)
                && report.Written == okIds.Count
                && report.Failed == expectedFailed
                && report.Errors.Count == expectedFailed
                && upsertFailIds.All(id => report.Errors.Any(e => e.Contains(id)));
        });
}
