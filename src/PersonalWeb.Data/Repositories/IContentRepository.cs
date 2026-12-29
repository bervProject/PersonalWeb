using PersonalWeb.Data.Models;

namespace PersonalWeb.Data.Repositories;

public interface IContentRepository<T> where T : ContentModel
{
    Task<IReadOnlyList<T>> ListAsync(CancellationToken ct = default);

    Task<T?> GetAsync(Guid id, CancellationToken ct = default);

    Task<T> CreateAsync(T item, CancellationToken ct = default);

    Task<T> UpdateAsync(T item, CancellationToken ct = default);

    Task DeleteAsync(Guid id, CancellationToken ct = default);
}

public interface IContentUpserter<T> where T : ContentModel
{
    /// <summary>Inserts or updates by <see cref="ContentModel.LegacyObjectId"/>. Used by the migrator.</summary>
    Task UpsertByLegacyIdAsync(T item, CancellationToken ct = default);
}
