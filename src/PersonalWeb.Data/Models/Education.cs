using Supabase.Postgrest.Attributes;

namespace PersonalWeb.Data.Models;

[Table("educations")]
public class Education : ContentModel
{
    [Column("degree")]
    public string Degree { get; set; } = string.Empty;

    [Column("institution")]
    public string? Institution { get; set; }

    [Column("location")]
    public string? Location { get; set; }

    [Column("date_label")]
    public string? DateLabel { get; set; }

    [Column("description")]
    public string? Description { get; set; }

    [Column("department_link")]
    public string? DepartmentLink { get; set; }

    [Column("start_date")]
    public DateTimeOffset? StartDate { get; set; }
}
