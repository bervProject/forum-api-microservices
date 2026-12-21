namespace ThreadService.Services;
using ThreadService.Model;
public interface IUpvoteServices
{
    Task<IResult> Add(Guid threadId, HttpRequest request);
    Task<IResult> Remove(Guid threadId, HttpRequest request);
    Task<IResult> GetPopular(Paginated paginated);
}
