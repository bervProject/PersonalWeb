using FluentValidation;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using PersonalWeb.Data.Models;
using PersonalWeb.Data.Validators;

namespace PersonalWeb.Admin.Tests.Properties;

/// <summary>
/// Feature: supabase-reset, Property 3: Validation accepts exactly the valid models.
/// The expected verdict is computed here from the rules (independently of the validators).
/// </summary>
public class ValidatorProperties
{
    private static readonly string?[] Texts = [null, "", " ", "\t", "a", "Title", "x y"];
    private static readonly string?[] Urls =
    [
        null, "", "  ", "http://a.com", "https://x.org/p?q=1", "ftp://x.com", "javascript:alert(1)",
        "not a url", "/relative", "http://", "mailto:a@b.c", "www.example.com"
    ];

    private static Gen<string?> Text => Gen.Elements(Texts);
    private static Gen<string?> Url => Gen.Elements(Urls);

    private static Gen<DateTimeOffset> Date =>
        Gen.Choose(0, 3000).Select(d => new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero).AddDays(d));

    private static Gen<DateTimeOffset?> OptDate =>
        Gen.OneOf(Gen.Constant<DateTimeOffset?>(null), Date.Select(d => (DateTimeOffset?)d));

    private static bool Blank(string? s) => string.IsNullOrWhiteSpace(s);
    private static bool Http(string? s) => !Blank(s) && Uri.TryCreate(s, UriKind.Absolute, out var u)
        && (u.Scheme == "http" || u.Scheme == "https");
    private static bool OptHttp(string? s) => Blank(s) || Http(s);

    private static Property Check<T>(Gen<T> gen, IValidator<T> validator, Func<T, bool> expected) =>
        Prop.ForAll(gen.ToArbitrary(), model => validator.Validate(model).IsValid == expected(model));

    [Property(MaxTest = 100)]
    [Trait("Feature", "supabase-reset, Property 3")]
    public Property Announcement_valid_iff_main_not_blank() =>
        Check(Text.Select(t => new Announcement { Main = t! }), new AnnouncementValidator(), m => !Blank(m.Main));

    [Property(MaxTest = 100)]
    [Trait("Feature", "supabase-reset, Property 3")]
    public Property Blog_valid_iff_title_and_http_link() =>
        Check(
            from t in Text from l in Url from d in Text
            select new Blog { Title = t!, Link = l!, Description = d },
            new BlogValidator(), m => !Blank(m.Title) && Http(m.Link));

    [Property(MaxTest = 100)]
    [Trait("Feature", "supabase-reset, Property 3")]
    public Property Certification_valid_iff_name_and_optional_http_link() =>
        Check(
            from n in Text from l in Url from a in OptDate
            select new Certification { Name = n!, Link = l, AchievedDate = a },
            new CertificationValidator(), m => !Blank(m.Name) && OptHttp(m.Link));

    [Property(MaxTest = 100)]
    [Trait("Feature", "supabase-reset, Property 3")]
    public Property Contact_valid_iff_title_and_address_not_blank() =>
        Check(
            from t in Text from a in Text
            select new Contact { Title = t!, Address = a! },
            new ContactValidator(), m => !Blank(m.Title) && !Blank(m.Address));

    [Property(MaxTest = 100)]
    [Trait("Feature", "supabase-reset, Property 3")]
    public Property Education_valid_iff_degree_and_optional_http_link() =>
        Check(
            from d in Text from l in Url
            select new Education { Degree = d!, DepartmentLink = l },
            new EducationValidator(), m => !Blank(m.Degree) && OptHttp(m.DepartmentLink));

    [Property(MaxTest = 100)]
    [Trait("Feature", "supabase-reset, Property 3")]
    public Property Experience_valid_iff_required_fields_link_and_date_order() =>
        Check(
            from j in Text from d in Text from l in Url from s in Date from e in OptDate
            select new Experience { Job = j!, Department = d!, DepartmentLink = l, StartDate = s, EndDate = e },
            new ExperienceValidator(),
            m => !Blank(m.Job) && !Blank(m.Department) && OptHttp(m.DepartmentLink)
                 && (m.EndDate is null || m.EndDate.Value >= m.StartDate));

    [Property(MaxTest = 100)]
    [Trait("Feature", "supabase-reset, Property 3")]
    public Property Research_valid_iff_title_and_optional_http_links() =>
        Check(
            from t in Text from a in Url from p in Url
            select new Research { Title = t!, AbstractUrl = a, PaperUrl = p },
            new ResearchValidator(), m => !Blank(m.Title) && OptHttp(m.AbstractUrl) && OptHttp(m.PaperUrl));
}
