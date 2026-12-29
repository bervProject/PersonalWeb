using System.Text.Json;

namespace PersonalWeb.Migrator;

public static class ParseFetcher
{
    /// <summary>
    /// Pages with skip/limit until a page returns fewer than <paramref name="pageSize"/> items.
    /// </summary>
    public static async Task<IReadOnlyList<JsonElement>> FetchAllAsync(
        IParseClient client,
        string className,
        int pageSize,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(pageSize, 0);

        var all = new List<JsonElement>();
        var skip = 0;
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var page = await client.GetPageAsync(className, skip, pageSize, ct).ConfigureAwait(false);
            all.AddRange(page);
            if (page.Count < pageSize)
            {
                break;
            }

            skip += page.Count;
        }

        return all;
    }
}
