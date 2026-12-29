namespace PersonalWeb.Data.Options;

public sealed class SupabaseOptions
{
    public const string SectionName = "Supabase";

    public string Url { get; set; } = string.Empty;

    public string AnonKey { get; set; } = string.Empty;

    public string ServiceRoleKey { get; set; } = string.Empty;

    /// <summary>Postgres schema holding the content tables. Must be an exposed schema in Supabase.</summary>
    public string Schema { get; set; } = DefaultSchema;

    public const string DefaultSchema = "api";
}