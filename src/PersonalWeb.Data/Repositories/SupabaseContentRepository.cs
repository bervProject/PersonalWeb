using PersonalWeb.Data.Models;
using Supabase.Postgrest.Exceptions;

namespace PersonalWeb.Data.Repositories;

/// <summary>PostgREST-backed repository. Intended for use with the service-role key.</summary>
public class SupabaseContentRepository<T> : IContentRepository<T>, IContentUpserter<T>
    where T : ContentModel, new()
{
    private readonly Supabase.Client _client;

    public SupabaseContentRepository(Supabase.Client client)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
    }

    public Task<IReadOnlyList<T>> ListAsync(CancellationToken ct = default) =>
        ExecuteAsync<IReadOnlyList<T>>(async () =>
        {
            var response = await _client.From<T>().Get(ct);
            return response.Models;
        });

    public Task<T?> GetAsync(Guid id, CancellationToken ct = default) =>
        ExecuteAsync<T?>(async () =>
        {
            var response = await _client.From<T>()
                .Filter("id", Supabase.Postgrest.Constants.Operator.Equals, id.ToString())
                .Limit(1)
                .Get(ct);
            return response.Models.FirstOrDefault();
        });

    public Task<T> CreateAsync(T item, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        return ExecuteAsync(async () =>
        {
            var response = await _client.From<T>().Insert(item, cancellationToken: ct);
            return response.Models.FirstOrDefault() ?? throw new ContentStoreException();
        });
    }

    public Task<T> UpdateAsync(T item, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        return ExecuteAsync(async () =>
        {
            var response = await _client.From<T>().Update(item, cancellationToken: ct);
            return response.Models.FirstOrDefault() ?? throw new ContentStoreException("The item was not found.");
        });
    }

    public Task DeleteAsync(Guid id, CancellationToken ct = default) =>
        ExecuteAsync<object?>(async () =>
        {
            await _client.From<T>()
                .Filter("id", Supabase.Postgrest.Constants.Operator.Equals, id.ToString())
                .Delete(cancellationToken: ct);
            return null;
        });

    public Task UpsertByLegacyIdAsync(T item, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (string.IsNullOrEmpty(item.LegacyObjectId))
        {
            throw new ContentStoreException("A legacy object id is required for upsert.");
        }

        return ExecuteAsync<object?>(async () =>
        {
            await _client.From<T>()
                .OnConflict("legacy_object_id")
                .Upsert(item, cancellationToken: ct);
            return null;
        });
    }

    private static async Task<TResult> ExecuteAsync<TResult>(Func<Task<TResult>> action)
    {
        try
        {
            return await action();
        }
        catch (PostgrestException ex)
        {
            // Keep the details (which may include SQL or key names) in the inner exception only.
            throw new ContentStoreException(ContentStoreException.SafeMessage, ex);
        }
        catch (HttpRequestException ex)
        {
            throw new ContentStoreException(ContentStoreException.SafeMessage, ex);
        }
    }
}
