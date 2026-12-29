using Supabase.Postgrest.Attributes;

namespace PersonalWeb.Data.Models;

[Table("contacts")]
public class Contact : ContentModel
{
    [Column("title")]
    public string Title { get; set; } = string.Empty;

    [Column("address")]
    public string Address { get; set; } = string.Empty;

    [Column("icon")]
    public string? Icon { get; set; }
}
