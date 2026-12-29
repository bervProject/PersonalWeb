using System.Text.Json;

namespace PersonalWeb.Migrator;

public interface IParseClient
{
    Task<JsonDocument> GetSchemasAsync(CancellationToken ct);

    Task<IReadOnlyList<JsonElement>> GetPageAsync(string className, int skip, int limit, CancellationToken ct);
}
