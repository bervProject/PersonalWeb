using System.Text.Json;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using PersonalWeb.Data.Models;
using PersonalWeb.Data.Repositories;

namespace PersonalWeb.Migrator.Tests;

public class DryRunProperties
{
    private sealed class FakeParseClient(IReadOnlyDictionary<string, List<JsonElement>> data) : IParseClient
    {
        public Task<JsonDocument> GetSchemasAsync(CancellationToken ct) => throw new NotSupportedException();

        public Task<IReadOnlyList<JsonElement>> GetPageAsync(string className, int skip, int limit, CancellationToken ct)
        {
            IReadOnlyList<JsonElement> page = data.TryGetValue(className, out var all)
                ? all.Skip(skip).Take(limit).ToList()
                : [];
            return Task.FromResult(page);
        }
    }

    private static List<JsonElement> MakeRecords(string prefix, int count) =>
        Enumerable.Range(0, count)
            .Select(i => JsonDocument.Parse($"{{\"objectId\":\"{prefix}{i}\",\"title\":\"t{i}\"}}").RootElement.Clone())
            .ToList();

    public static Arbitrary<(int Blogs, int Researches, int BatchSize)> InputsArb() =>
        Gen.Zip(Gen.Choose(0, 80), Gen.Zip(Gen.Choose(0, 80), Gen.Choose(1, 30)))
            .Select(p => (p.Item1, p.Item2.Item1, p.Item2.Item2))
            .ToArbitrary();

    /// Feature: supabase-reset, Property 9: Dry-run writes nothing and reports accurate counts
    /// **Validates: Requirements 8.7**
    [Property(MaxTest = 100)]
    public Property DryRunWritesNothingAndReportsFetchedCounts() =>
        Prop.ForAll(InputsArb(), t =>
        {
            var data = new Dictionary<string, List<JsonElement>>
            {
                ["Blog"] = MakeRecords("b", t.Blogs),
                ["Research"] = MakeRecords("r", t.Researches),
            };
            var blogs = new InMemoryContentRepository<Blog>();
            var researches = new InMemoryContentRepository<Research>();
            var runner = MigrationRunner.Create(
                new FakeParseClient(data),
                type => type == typeof(IContentUpserter<Blog>) ? blogs
                    : type == typeof(IContentUpserter<Research>) ? researches
                    : Activator.CreateInstance(typeof(InMemoryContentRepository<>).MakeGenericType(type.GetGenericArguments()[0]))!,
                t.BatchSize);

            var reports = runner.RunAsync(["Blog", "Research"], dryRun: true, CancellationToken.None)
                .GetAwaiter().GetResult();

            var storeUnchanged = blogs.ListAsync().GetAwaiter().GetResult().Count == 0
                && researches.ListAsync().GetAwaiter().GetResult().Count == 0;
            var blogReport = reports.Single(r => r.Class == "Blog");
            var researchReport = reports.Single(r => r.Class == "Research");

            return storeUnchanged
                && blogReport.Fetched == t.Blogs && blogReport.Written == 0 && blogReport.Failed == 0
                && researchReport.Fetched == t.Researches && researchReport.Written == 0 && researchReport.Failed == 0;
        });
}
