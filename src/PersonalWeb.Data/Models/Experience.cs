using Supabase.Postgrest.Attributes;

namespace PersonalWeb.Data.Models;

[Table("experiences")]
public class Experience : ContentModel
{
    [Column("job")]
    public string Job { get; set; } = string.Empty;

    [Column("department")]
    public string Department { get; set; } = string.Empty;

    [Column("department_link")]
    public string? DepartmentLink { get; set; }

    [Column("description")]
    public string? Description { get; set; }

    [Column("start_date")]
    public DateTimeOffset StartDate { get; set; }

    [Column("end_date")]
    public DateTimeOffset? EndDate { get; set; }
}
