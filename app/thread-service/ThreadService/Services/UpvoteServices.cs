namespace ThreadService.Services;
using ThreadService.Model;
using ThreadService.Repository;
public class UpvoteServices : IUpvoteServices
{
    private readonly IUpvoteRepository _upvoteRepository;
    private readonly IThreadRepository _threadRepository;
    private readonly IAuthService _authService;
    private readonly ILogger<UpvoteServices> _logger;
    public UpvoteServices(IUpvoteRepository upvoteRepository, IThreadRepository threadRepository, IAuthService authService, ILogger<UpvoteServices> logger)
    {
        _upvoteRepository = upvoteRepository;
        _threadRepository = threadRepository;
        _authService = authService;
        _logger = logger;
    }
    public Task<IResult> Add(Guid threadId, HttpRequest request)
    {
        return Apply(threadId, request, _upvoteRepository.Add, "add upvote");
    }
    public Task<IResult> Remove(Guid threadId, HttpRequest request)
    {
        return Apply(threadId, request, _upvoteRepository.Remove, "remove upvote");
    }
    public async Task<IResult> GetPopular(Paginated paginated)
    {
        var invalid = PagingValidator.Validate(paginated);
        if (invalid is not null)
        {
            return invalid;
        }
        try
        {
            var threads = await _upvoteRepository.GetPopular(paginated);
            return Results.Ok(threads);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error when getting popular threads.");
            return Results.BadRequest();
        }
    }
    private async Task<IResult> Apply(Guid threadId, HttpRequest request, Func<Guid, Guid, Task> action, string description)
    {
        try
        {
            var bearerToken = request.Headers.Authorization.ToString();
            var (success, userId) = await _authService.Verify(bearerToken);
            if (!success)
            {
                return Results.Unauthorized();
            }
            if (!await _threadRepository.Exists(threadId))
            {
                return Results.NotFound();
            }
            await action(threadId, userId);
            return Results.Ok();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error when trying to {Description}.", description);
            return Results.BadRequest();
        }
    }
}
