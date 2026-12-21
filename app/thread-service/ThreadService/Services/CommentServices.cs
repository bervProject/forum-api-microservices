namespace ThreadService.Services;

using ThreadService.Model;
using ThreadService.Repository;

public class CommentServices : ICommentServices
{
    private readonly ICommentRepository _commentRepository;
    private readonly IThreadRepository _threadRepository;
    private readonly IAuthService _authService;
    private readonly ILogger<CommentServices> _logger;

    public CommentServices(
        ICommentRepository commentRepository,
        IThreadRepository threadRepository,
        IAuthService authService,
        ILogger<CommentServices> logger)
    {
        _commentRepository = commentRepository;
        _threadRepository = threadRepository;
        _authService = authService;
        _logger = logger;
    }

    public async Task<IResult> Insert(Guid threadId, Comments comment, HttpRequest request)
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
            if (string.IsNullOrWhiteSpace(comment?.Comment))
            {
                return Results.BadRequest();
            }
            if (comment.ReplyId.HasValue)
            {
                var parent = await _commentRepository.GetById(comment.ReplyId.Value);
                if (parent == null || parent.ThreadId != threadId)
                {
                    return Results.BadRequest();
                }
            }
            comment.Id = Guid.Empty;
            comment.ThreadId = threadId;
            comment.AuthorId = userId;
            comment.User = null;
            var created = await _commentRepository.Insert(comment);
            return Results.Ok(created);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error when insert new comment.");
            return Results.BadRequest();
        }
    }

    public async Task<IResult> GetByThreadId(Guid threadId, Paginated paginated)
    {
        var invalid = PagingValidator.Validate(paginated);
        if (invalid != null)
        {
            return invalid;
        }
        if (!await _threadRepository.Exists(threadId))
        {
            return Results.NotFound();
        }
        var comments = await _commentRepository.GetByThreadId(threadId, paginated);
        return Results.Ok(comments);
    }

    public async Task<IResult> Delete(Guid threadId, Guid commentId, HttpRequest request)
    {
        try
        {
            var bearerToken = request.Headers.Authorization.ToString();
            var (success, userId) = await _authService.Verify(bearerToken);
            if (!success)
            {
                return Results.Unauthorized();
            }
            var comment = await _commentRepository.GetById(commentId);
            if (comment == null || comment.ThreadId != threadId)
            {
                return Results.NotFound();
            }
            if (comment.AuthorId != userId)
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }
            await _commentRepository.Delete(commentId);
            return Results.Ok();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error when delete comment.");
            return Results.BadRequest();
        }
    }
}
