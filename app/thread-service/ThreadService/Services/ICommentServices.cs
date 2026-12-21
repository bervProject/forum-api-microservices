namespace ThreadService.Services;

using ThreadService.Model;

public interface ICommentServices
{
    Task<IResult> Insert(Guid threadId, Comments comment, HttpRequest request);
    Task<IResult> GetByThreadId(Guid threadId, Paginated paginated);
    Task<IResult> Delete(Guid threadId, Guid commentId, HttpRequest request);
}
