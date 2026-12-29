using Supabase.Postgrest.Attributes;

namespace PersonalWeb.Data.Models;

[Table("researches")]
public class Research : ContentModel
{
    [Column("title")]
    public string Title { get; set; } = string.Empty;

    [Column("abstract_url")]
    public string? AbstractUrl { get; set; }

    [Column("paper_url")]
    public string? PaperUrl { get; set; }

    [Column("published_label")]
    public string? PublishedLabel { get; set; }
}
