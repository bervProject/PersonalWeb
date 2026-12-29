using System.Globalization;
using System.Text.Json;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;

namespace PersonalWeb.Migrator.Tests;

public class ParseDateProperties
{
    private static readonly long MinMs = new DateTimeOffset(1970, 1, 2, 0, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();
    private static readonly long MaxMs = new DateTimeOffset(2100, 1, 1, 0, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();

    public static Arbitrary<(long Ms, int OffsetMinutes)> InstantArb() =>
        Gen.Zip(
                Gen.Choose(0, int.MaxValue).Select(i => MinMs + (long)(i / (double)int.MaxValue * (MaxMs - MinMs))),
                Gen.Choose(-14 * 60, 14 * 60))
            .ToArbitrary();

    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement.Clone();

    /// Feature: supabase-reset, Property 7: Parse date shapes normalize to the same UTC instant
    /// **Validates: Requirements 8.4**
    [Property(MaxTest = 100)]
    public Property DateShapesNormalizeToSameUtcInstant() =>
        Prop.ForAll(InstantArb(), t =>
        {
            var instant = DateTimeOffset.FromUnixTimeMilliseconds(t.Ms);
            var local = instant.ToOffset(TimeSpan.FromMinutes(t.OffsetMinutes));
            var utcIso = instant.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
            var offsetIso = local.ToString("yyyy-MM-dd'T'HH:mm:ss.fffzzz", CultureInfo.InvariantCulture);

            var results = new[]
            {
                ParseDate.Normalize(Parse($"{{\"__type\":\"Date\",\"iso\":\"{utcIso}\"}}")),
                ParseDate.Normalize(Parse($"\"{utcIso}\"")),
                ParseDate.Normalize(Parse($"{{\"__type\":\"Date\",\"iso\":\"{offsetIso}\"}}")),
                ParseDate.Normalize(Parse($"\"{offsetIso}\"")),
            };

            return results.All(r => r is { } v && v.Offset == TimeSpan.Zero && v == instant);
        });

    /// Feature: supabase-reset, Property 7: null shapes normalize to null
    /// **Validates: Requirements 8.4**
    [Fact]
    public void NullShapesNormalizeToNull()
    {
        Assert.Null(ParseDate.Normalize(null));
        Assert.Null(ParseDate.Normalize(Parse("null")));
    }
}
