namespace ThreadService.Repository;

using ThreadService.Model;

public interface ICommentRepository
{
    Task<Comments?> GetById(Guid id);
    Task<Comments> Insert(Comments comment);
    Task<List<Comments>> GetByThreadId(Guid threadId, Paginated paginated);
    Task Delete(Guid id);
}
