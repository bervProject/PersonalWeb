using System.Text.Json;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
namespace PersonalWeb.Migrator.Tests;

public class ParseFetcherProperties
{
    private sealed class PagedFakeClient(IReadOnlyList<JsonElement> records) : IParseClient
    {
        public Task<JsonDocument> GetSchemasAsync(CancellationToken ct) => throw new NotSupportedException();

        public Task<IReadOnlyList<JsonElement>> GetPageAsync(string className, int skip, int limit, CancellationToken ct)
        {
            IReadOnlyList<JsonElement> page = records.Skip(skip).Take(limit).ToList();
            return Task.FromResult(page);
        }
    }

    public static Arbitrary<(int Total, int PageSize)> SizesArb() =>
        Gen.Zip(Gen.Choose(0, 300), Gen.Choose(1, 60)).ToArbitrary();

    /// Feature: supabase-reset, Property 8: Pagination returns every record exactly once
    /// **Validates: Requirements 8.5**
    [Property(MaxTest = 100)]
    public Property PaginationReturnsEveryRecordExactlyOnceInOrder() =>
        Prop.ForAll(SizesArb(), t =>
        {
            var records = Enumerable.Range(0, t.Total)
                .Select(i => JsonDocument.Parse($"{{\"objectId\":\"id{i}\"}}").RootElement.Clone())
                .ToList();
            var result = ParseFetcher
                .FetchAllAsync(new PagedFakeClient(records), "Blog", t.PageSize, CancellationToken.None)
                .GetAwaiter().GetResult();
            var expected = records.Select(r => r.GetProperty("objectId").GetString()).ToList();
            var actual = result.Select(r => r.GetProperty("objectId").GetString()).ToList();
            return expected.SequenceEqual(actual);
        });
}
