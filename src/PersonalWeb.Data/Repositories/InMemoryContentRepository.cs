using System.Collections.Concurrent;
using PersonalWeb.Data.Models;

namespace PersonalWeb.Data.Repositories;

/// <summary>In-memory implementation for tests. Mimics the database id, timestamp, and unique legacy id behavior.</summary>
public class InMemoryContentRepository<T> : IContentRepository<T>, IContentUpserter<T>
    where T : ContentModel
{
    private readonly ConcurrentDictionary<Guid, T> _items = new();
    private readonly object _gate = new();

    public Task<IReadOnlyList<T>> ListAsync(CancellationToken ct = default)
    {
        lock (_gate)
        {
            IReadOnlyList<T> list = _items.Values.OrderBy(x => x.CreatedAt).ThenBy(x => x.Id).ToList();
            return Task.FromResult(list);
        }
    }

    public Task<T?> GetAsync(Guid id, CancellationToken ct = default)
    {
        lock (_gate)
        {
            return Task.FromResult(_items.TryGetValue(id, out var item) ? item : null);
        }
    }

    public Task<T> CreateAsync(T item, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        lock (_gate)
        {
            EnsureLegacyIdUnique(item.LegacyObjectId, null);
            InsertNew(item);
            return Task.FromResult(item);
        }
    }

    public Task<T> UpdateAsync(T item, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        lock (_gate)
        {
            if (!_items.TryGetValue(item.Id, out var existing))
            {
                throw new ContentStoreException("The item was not found.");
            }

            EnsureLegacyIdUnique(item.LegacyObjectId, item.Id);
            item.CreatedAt = existing.CreatedAt;
            item.UpdatedAt = NextTimestamp(existing.UpdatedAt);
            _items[item.Id] = item;
            return Task.FromResult(item);
        }
    }

    public Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        lock (_gate)
        {
            _items.TryRemove(id, out _);
            return Task.CompletedTask;
        }
    }

    public Task UpsertByLegacyIdAsync(T item, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (string.IsNullOrEmpty(item.LegacyObjectId))
        {
            throw new ContentStoreException("A legacy object id is required for upsert.");
        }

        lock (_gate)
        {
            var existing = _items.Values.FirstOrDefault(x => x.LegacyObjectId == item.LegacyObjectId);
            if (existing is null)
            {
                InsertNew(item);
            }
            else
            {
                item.Id = existing.Id;
                item.CreatedAt = existing.CreatedAt;
                item.UpdatedAt = NextTimestamp(existing.UpdatedAt);
                _items[item.Id] = item;
            }

            return Task.CompletedTask;
        }
    }

    private void InsertNew(T item)
    {
        if (item.Id == Guid.Empty)
        {
            item.Id = Guid.NewGuid();
        }

        if (_items.ContainsKey(item.Id))
        {
            throw new ContentStoreException("An item with the same id already exists.");
        }

        var now = DateTimeOffset.UtcNow;
        item.CreatedAt = now;
        item.UpdatedAt = now;
        _items[item.Id] = item;
    }

    private void EnsureLegacyIdUnique(string? legacyId, Guid? exceptId)
    {
        if (string.IsNullOrEmpty(legacyId))
        {
            return;
        }

        if (_items.Values.Any(x => x.LegacyObjectId == legacyId && x.Id != exceptId))
        {
            throw new ContentStoreException("An item with the same legacy object id already exists.");
        }
    }

    // Guarantees updated_at strictly increases, even when the clock has not advanced.
    private static DateTimeOffset NextTimestamp(DateTimeOffset previous)
    {
        var now = DateTimeOffset.UtcNow;
        return now > previous ? now : previous.AddTicks(1);
    }
}
