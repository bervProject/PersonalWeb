using Supabase.Postgrest.Attributes;

namespace PersonalWeb.Data.Models;

[Table("announcements")]
public class Announcement : ContentModel
{
    [Column("main")]
    public string Main { get; set; } = string.Empty;
}
