namespace ThreadService.Repository;

using ThreadService.Model;

public interface IUpvoteRepository
{
    /// <summary>Idempotent: adding an existing upvote is a no-op.</summary>
    Task Add(Guid threadId, Guid authorId);
    Task Remove(Guid threadId, Guid authorId);
    /// <summary>Threads ordered by (upvote count desc, thread id asc); zero-upvote threads come last.</summary>
    Task<List<PopularThread>> GetPopular(Paginated paginated);
}
