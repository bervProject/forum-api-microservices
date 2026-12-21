using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using ThreadService.Model;
using ThreadService.Repository;
using ThreadService.Services;
using Xunit;

namespace ThreadService.Tests;

/// <summary>
/// Feature: forum-improvements, Property 7: Comment author is the verified user.
/// For any verified user id and valid comment text, the stored Comment has AuthorId equal to
/// that user id, regardless of any AuthorId in the request body.
/// **Validates: Requirements 6.1**
/// </summary>
public class CommentAuthorTests
{
    [Property(MaxTest = SmokeTests.MinIterations)]
    public bool StoredComment_AuthorIsVerifiedUser(Guid verifiedUserId, Guid bodyAuthorId, Guid threadId, NonWhiteSpaceString text)
    {
        var comments = new FakeCommentRepository();
        var service = new CommentServices(
            comments,
            new FakeThreadRepository(),
            new FakeAuthService(verifiedUserId),
            NullLogger<CommentServices>.Instance);

        var body = new Comments { Comment = text.Get, AuthorId = bodyAuthorId };
        var http = new DefaultHttpContext();
        http.Request.Headers.Authorization = "Bearer token";

        service.Insert(threadId, body, http.Request).GetAwaiter().GetResult();

        return comments.Stored.Count == 1
            && comments.Stored[0].AuthorId == verifiedUserId
            && comments.Stored[0].ThreadId == threadId;
    }

    private sealed class FakeAuthService : IAuthService
    {
        private readonly Guid _userId;
        public FakeAuthService(Guid userId) => _userId = userId;
        public Task<(bool, Guid)> Verify(string bearerToken) => Task.FromResult((true, _userId));
    }

    private sealed class FakeCommentRepository : ICommentRepository
    {
        public List<Comments> Stored { get; } = new();
        public Task<Comments?> GetById(Guid id) => Task.FromResult(Stored.FirstOrDefault(c => c.Id == id));
        public Task<Comments> Insert(Comments comment)
        {
            Stored.Add(comment);
            return Task.FromResult(comment);
        }
        public Task<List<Comments>> GetByThreadId(Guid threadId, Paginated paginated) =>
            Task.FromResult(Stored.Where(c => c.ThreadId == threadId).ToList());
        public Task Delete(Guid id)
        {
            Stored.RemoveAll(c => c.Id == id);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeThreadRepository : IThreadRepository
    {
        public Task<List<Threads>> GetThreads(Paginated paginated) => Task.FromResult(new List<Threads>());
        public Task<List<Threads>> SearchThreads(string keyword) => Task.FromResult(new List<Threads>());
        public Task<Threads?> GetThreadById(Guid id) => Task.FromResult<Threads?>(null);
        public Task<List<Threads>> GetThreadsByUserId(Guid userId) => Task.FromResult(new List<Threads>());
        public Task<Threads?> Insert(Threads thread) => Task.FromResult<Threads?>(thread);
        public Task<Threads?> Update(Guid id, Threads thread) => Task.FromResult<Threads?>(thread);
        public Task Delete(Guid id) => Task.CompletedTask;
        public Task<bool> Exists(Guid id) => Task.FromResult(true);
    }
}
