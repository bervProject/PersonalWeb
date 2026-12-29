using System.Text.Json;
using PersonalWeb.Data.Models;
using PersonalWeb.Data.Validators;

namespace PersonalWeb.Migrator.Mappers;

/// <summary>Maps one Parse record to a content model. Pure and deterministic.</summary>
public interface IRecordMapper<T> where T : ContentModel
{
    /// <summary>The Back4App class name this mapper reads.</summary>
    string ParseClass { get; }

    /// <summary>
    /// Maps the record. Link fields that fail URL validation are still mapped, and a message is added to
    /// <paramref name="warnings"/> when it is supplied.
    /// </summary>
    /// <exception cref="FormatException">A required field is missing or a date is malformed.</exception>
    T Map(JsonElement parseRecord, ICollection<string>? warnings = null);
}

public abstract class RecordMapper<T> : IRecordMapper<T> where T : ContentModel, new()
{
    public abstract string ParseClass { get; }

    public T Map(JsonElement parseRecord, ICollection<string>? warnings = null)
    {
        if (parseRecord.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException($"{ParseClass} record is not a JSON object.");
        }

        var objectId = GetString(parseRecord, "objectId");
        if (string.IsNullOrWhiteSpace(objectId))
        {
            throw new FormatException($"{ParseClass} record has no objectId.");
        }

        var model = new T { LegacyObjectId = objectId };
        Populate(model, parseRecord, new Context(ParseClass, objectId, warnings));
        return model;
    }

    protected abstract void Populate(T model, JsonElement record, Context context);

    protected static string? GetString(JsonElement record, string name) =>
        record.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    protected static DateTimeOffset? GetDate(JsonElement record, string name) =>
        record.TryGetProperty(name, out var value) ? ParseDate.Normalize(value) : null;

    protected static string Required(JsonElement record, string name) => GetString(record, name) ?? string.Empty;

    /// <summary>Returns the value unchanged, adding a warning if it is non-empty and not an http/https URL.</summary>
    protected static string? Link(string? value, string field, Context context)
    {
        if (!UrlRules.IsEmptyOrHttpUrl(value))
        {
            context.Warn(field);
        }
        return value;
    }

    protected sealed record Context(string ParseClass, string ObjectId, ICollection<string>? Warnings)
    {
        public void Warn(string field) =>
            Warnings?.Add($"{ParseClass} {ObjectId}: field '{field}' is not an absolute http/https URL; migrated as is.");
    }
}

public sealed class AnnouncementMapper : RecordMapper<Announcement>
{
    public override string ParseClass => "Announcement";

    protected override void Populate(Announcement model, JsonElement record, Context context) =>
        model.Main = Required(record, "main");
}

public sealed class BlogMapper : RecordMapper<Blog>
{
    public override string ParseClass => "Blog";

    protected override void Populate(Blog model, JsonElement record, Context context)
    {
        model.Title = Required(record, "title");
        var link = Required(record, "link");
        // The blog link is required, so an empty value is also reported.
        if (!UrlRules.IsHttpUrl(link))
        {
            context.Warn("link");
        }
        model.Link = link;
        model.Description = GetString(record, "description");
        model.Icon = GetString(record, "icon");
    }
}

public sealed class CertificationMapper : RecordMapper<Certification>
{
    public override string ParseClass => "Certification";

    protected override void Populate(Certification model, JsonElement record, Context context)
    {
        model.Name = Required(record, "Name");
        model.AchievedDate = GetDate(record, "AchievedDate");
        model.Expiration = GetDate(record, "Expiration");
        model.Link = Link(GetString(record, "Link"), "Link", context);
        model.Source = GetString(record, "Source");
        model.SourceCertificationId = GetString(record, "SourceCertificationId");
    }
}

public sealed class ContactMapper : RecordMapper<Contact>
{
    public override string ParseClass => "Contact";

    protected override void Populate(Contact model, JsonElement record, Context context)
    {
        model.Title = Required(record, "title");
        model.Address = Required(record, "address");
        model.Icon = GetString(record, "icon");
    }
}

public sealed class EducationMapper : RecordMapper<Education>
{
    public override string ParseClass => "Education";

    protected override void Populate(Education model, JsonElement record, Context context)
    {
        model.Degree = Required(record, "degree");
        model.Institution = GetString(record, "institution");
        model.Location = GetString(record, "location");
        model.DateLabel = GetString(record, "date");
        model.Description = GetString(record, "description");
        model.DepartmentLink = Link(GetString(record, "departmentLink"), "departmentLink", context);
        model.StartDate = GetDate(record, "startDate");
    }
}

public sealed class ExperienceMapper : RecordMapper<Experience>
{
    public override string ParseClass => "Experience";

    protected override void Populate(Experience model, JsonElement record, Context context)
    {
        model.Job = Required(record, "job");
        model.Department = Required(record, "department");
        model.DepartmentLink = Link(GetString(record, "departmentLink"), "departmentLink", context);
        model.Description = GetString(record, "description");
        model.StartDate = GetDate(record, "startDate")
            ?? throw new FormatException($"{ParseClass} {context.ObjectId} has no startDate.");
        model.EndDate = GetDate(record, "endDate");
    }
}

public sealed class ResearchMapper : RecordMapper<Research>
{
    public override string ParseClass => "Research";

    protected override void Populate(Research model, JsonElement record, Context context)
    {
        model.Title = Required(record, "title");
        model.AbstractUrl = Link(GetString(record, "abstract"), "abstract", context);
        model.PaperUrl = Link(GetString(record, "paper"), "paper", context);
        model.PublishedLabel = GetString(record, "publishData");
    }
}
