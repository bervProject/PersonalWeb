using Supabase.Postgrest.Attributes;

namespace PersonalWeb.Data.Models;

[Table("certifications")]
public class Certification : ContentModel
{
    [Column("name")]
    public string Name { get; set; } = string.Empty;

    [Column("achieved_date")]
    public DateTimeOffset? AchievedDate { get; set; }

    [Column("expiration")]
    public DateTimeOffset? Expiration { get; set; }

    [Column("link")]
    public string? Link { get; set; }
    [Column("source")]
    public string? Source { get; set; }
    [Column("source_certification_id")]
    public string? SourceCertificationId { get; set; }
}
