using Supabase.Postgrest.Attributes;

namespace PersonalWeb.Data.Models;

[Table("blogs")]
public class Blog : ContentModel
{
    [Column("title")]
    public string Title { get; set; } = string.Empty;

    [Column("link")]
    public string Link { get; set; } = string.Empty;

    [Column("description")]
    public string? Description { get; set; }

    [Column("icon")]
    public string? Icon { get; set; }
}
