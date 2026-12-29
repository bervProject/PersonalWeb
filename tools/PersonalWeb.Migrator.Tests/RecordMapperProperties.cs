using System.Reflection;
using System.Text.Json;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using PersonalWeb.Data.Models;
using PersonalWeb.Migrator.Mappers;

namespace PersonalWeb.Migrator.Tests;

public class RecordMapperProperties
{
    private static readonly long MinMs = new DateTimeOffset(1970, 1, 2, 0, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();
    private static readonly long MaxMs = new DateTimeOffset(2100, 1, 1, 0, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();
    private const string Alphabet = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 -_é";

    private static Arbitrary<int> SeedArb() => Gen.Choose(0, int.MaxValue).ToArbitrary();

    private static string Text(Random rng)
    {
        var chars = Enumerable.Range(0, rng.Next(1, 13)).Select(_ => Alphabet[rng.Next(Alphabet.Length)]).ToArray();
        var s = new string(chars).Trim();
        return s.Length == 0 ? "x" : s;
    }

    private static string? OptText(Random rng) => rng.Next(3) == 0 ? null : Text(rng);

    // Either a valid http(s) URL or arbitrary text, so the warning path is exercised too.
    private static string? OptLink(Random rng) => rng.Next(4) switch
    {
        0 => null,
        1 => Text(rng),
        _ => $"https://example.com/{Text(rng).Replace(' ', '-')}",
    };

    private static DateTimeOffset Instant(Random rng) =>
        DateTimeOffset.FromUnixTimeMilliseconds(MinMs + rng.NextInt64(MaxMs - MinMs));

    private static object DateValue(Random rng, DateTimeOffset instant)
    {
        var iso = instant.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", System.Globalization.CultureInfo.InvariantCulture);
        return rng.Next(2) == 0 ? new Dictionary<string, object?> { ["__type"] = "Date", ["iso"] = iso } : iso;
    }

    // Adds an optional string field (null means absent or JSON null) and returns the expected value.
    private static string? PutOpt(Dictionary<string, object?> d, Random rng, string name, bool link = false)
    {
        var v = link ? OptLink(rng) : OptText(rng);
        if (v is not null || rng.Next(2) == 0)
        {
            d[name] = v;
        }
        return v;
    }

    private static DateTimeOffset? PutDate(Dictionary<string, object?> d, Random rng, string name, bool required = false)
    {
        if (!required && rng.Next(3) == 0)
        {
            if (rng.Next(2) == 0)
            {
                d[name] = null;
            }
            return null;
        }
        var instant = Instant(rng);
        d[name] = DateValue(rng, instant);
        return instant;
    }

    private static string PutReq(Dictionary<string, object?> d, Random rng, string name)
    {
        var v = Text(rng);
        d[name] = v;
        return v;
    }

    private static Dictionary<string, object?> NewRecord(Random rng, out string objectId)
    {
        objectId = Text(rng).Replace(' ', 'o');
        return new Dictionary<string, object?> { ["objectId"] = objectId, ["createdAt"] = "2020-01-01T00:00:00.000Z" };
    }

    private static JsonElement ToElement(Dictionary<string, object?> d) =>
        JsonSerializer.SerializeToElement(d);

    // Compares the public properties declared on the content model types.
    private static bool SameModel<T>(T a, T b) where T : ContentModel =>
        typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.DeclaringType!.Namespace == typeof(ContentModel).Namespace)
            .All(p => Equals(p.GetValue(a), p.GetValue(b)));

    private static Property Check<T>(IRecordMapper<T> mapper, Func<Random, Dictionary<string, object?>, Func<T, bool>> build)
        where T : ContentModel =>
        Prop.ForAll(SeedArb(), seed =>
        {
            var rng = new Random(seed);
            var record = NewRecord(rng, out var objectId);
            var expect = build(rng, record);
            var element = ToElement(record);

            var first = mapper.Map(element);
            var second = mapper.Map(element);

            return first.LegacyObjectId == objectId && expect(first) && SameModel(first, second);
        });

    /// Feature: supabase-reset, Property 5: Mapping preserves identity and fields (Announcement)
    /// **Validates: Requirements 8.2, 8.6**
    [Property(MaxTest = 100)]
    public Property AnnouncementMapping() => Check(new AnnouncementMapper(), (rng, d) =>
    {
        var main = PutReq(d, rng, "main");
        return m => m.Main == main;
    });

    /// Feature: supabase-reset, Property 5: Mapping preserves identity and fields (Blog)
    /// **Validates: Requirements 8.2, 8.6**
    [Property(MaxTest = 100)]
    public Property BlogMapping() => Check(new BlogMapper(), (rng, d) =>
    {
        var title = PutReq(d, rng, "title");
        var link = OptLink(rng) ?? "https://example.com";
        d["link"] = link;
        var desc = PutOpt(d, rng, "description");
        var icon = PutOpt(d, rng, "icon");
        return m => m.Title == title && m.Link == link && m.Description == desc && m.Icon == icon;
    });

    /// Feature: supabase-reset, Property 5: Mapping preserves identity and fields (Certification)
    /// **Validates: Requirements 8.2, 8.6**
    [Property(MaxTest = 100)]
    public Property CertificationMapping() => Check(new CertificationMapper(), (rng, d) =>
    {
        var name = PutReq(d, rng, "Name");
        var achieved = PutDate(d, rng, "AchievedDate");
        var expiration = PutDate(d, rng, "Expiration");
        var link = PutOpt(d, rng, "Link", link: true);
        var source = PutOpt(d, rng, "Source");
        var sourceId = PutOpt(d, rng, "SourceCertificationId");
        return m => m.Name == name && m.AchievedDate == achieved && m.Expiration == expiration && m.Link == link && m.Source == source && m.SourceCertificationId == sourceId;
    });

    /// Feature: supabase-reset, Property 5: Mapping preserves identity and fields (Contact)
    /// **Validates: Requirements 8.2, 8.6**
    [Property(MaxTest = 100)]
    public Property ContactMapping() => Check(new ContactMapper(), (rng, d) =>
    {
        var title = PutReq(d, rng, "title");
        var address = PutReq(d, rng, "address");
        var icon = PutOpt(d, rng, "icon");
        return m => m.Title == title && m.Address == address && m.Icon == icon;
    });

    /// Feature: supabase-reset, Property 5: Mapping preserves identity and fields (Education)
    /// **Validates: Requirements 8.2, 8.6**
    [Property(MaxTest = 100)]
    public Property EducationMapping() => Check(new EducationMapper(), (rng, d) =>
    {
        var degree = PutReq(d, rng, "degree");
        var institution = PutOpt(d, rng, "institution");
        var location = PutOpt(d, rng, "location");
        var label = PutOpt(d, rng, "date");
        var desc = PutOpt(d, rng, "description");
        var link = PutOpt(d, rng, "departmentLink", link: true);
        var start = PutDate(d, rng, "startDate");
        return m => m.Degree == degree && m.Institution == institution && m.Location == location
            && m.DateLabel == label && m.Description == desc && m.DepartmentLink == link && m.StartDate == start;
    });

    /// Feature: supabase-reset, Property 5: Mapping preserves identity and fields (Experience)
    /// **Validates: Requirements 8.2, 8.6**
    [Property(MaxTest = 100)]
    public Property ExperienceMapping() => Check(new ExperienceMapper(), (rng, d) =>
    {
        var job = PutReq(d, rng, "job");
        var department = PutReq(d, rng, "department");
        var link = PutOpt(d, rng, "departmentLink", link: true);
        var desc = PutOpt(d, rng, "description");
        var start = PutDate(d, rng, "startDate", required: true);
        var end = PutDate(d, rng, "endDate");
        return m => m.Job == job && m.Department == department && m.DepartmentLink == link
            && m.Description == desc && m.StartDate == start && m.EndDate == end;
    });

    /// Feature: supabase-reset, Property 5: Mapping preserves identity and fields (Research)
    /// **Validates: Requirements 8.2, 8.6**
    [Property(MaxTest = 100)]
    public Property ResearchMapping() => Check(new ResearchMapper(), (rng, d) =>
    {
        var title = PutReq(d, rng, "title");
        var abs = PutOpt(d, rng, "abstract", link: true);
        var paper = PutOpt(d, rng, "paper", link: true);
        var published = PutOpt(d, rng, "publishData");
        return m => m.Title == title && m.AbstractUrl == abs && m.PaperUrl == paper && m.PublishedLabel == published;
    });
}
