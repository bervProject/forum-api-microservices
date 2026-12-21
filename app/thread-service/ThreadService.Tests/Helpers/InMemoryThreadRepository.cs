using ThreadService.Model;
using ThreadService.Repository;

namespace ThreadService.Tests.Helpers;

/// <summary>Minimal in-memory IThreadRepository for service-level tests.</summary>
public sealed class InMemoryThreadRepository : IThreadRepository
{
    private readonly Dictionary<Guid, Threads> _items = new();

    public Task<List<Threads>> GetThreads(Paginated paginated) =>
        Task.FromResult(_items.Values.OrderBy(t => t.Id)
            .Skip(Math.Max(0, paginated.Page - 1) * paginated.Limit).Take(paginated.Limit).ToList());

    public Task<List<Threads>> SearchThreads(string keyword) =>
        Task.FromResult(_items.Values.Where(t =>
            (t.Title?.Contains(keyword, StringComparison.OrdinalIgnoreCase) ?? false) ||
            (t.Post?.Contains(keyword, StringComparison.OrdinalIgnoreCase) ?? false)).ToList());

    public Task<Threads?> GetThreadById(Guid id) =>
        Task.FromResult(_items.TryGetValue(id, out var t) ? t : null);

    public Task<List<Threads>> GetThreadsByUserId(Guid userId) =>
        Task.FromResult(_items.Values.Where(t => t.AuthorId == userId).ToList());

    public Task<Threads?> Insert(Threads thread)
    {
        if (thread.Id == Guid.Empty) thread.Id = Guid.NewGuid();
        _items[thread.Id] = thread;
        return Task.FromResult<Threads?>(thread);
    }

    public Task<Threads?> Update(Guid id, Threads thread)
    {
        if (!_items.ContainsKey(id)) return Task.FromResult<Threads?>(null);
        thread.Id = id;
        _items[id] = thread;
        return Task.FromResult<Threads?>(thread);
    }

    public Task Delete(Guid id)
    {
        _items.Remove(id);
        return Task.CompletedTask;
    }

    public Task<bool> Exists(Guid id) => Task.FromResult(_items.ContainsKey(id));
}
