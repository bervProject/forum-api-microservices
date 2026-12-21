using FsCheck.Xunit;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using ThreadService.Model;
using ThreadService.Repository;
using ThreadService.Services;

namespace ThreadService.Tests;

/// <summary>
/// Feature: forum-improvements, Property 6: Invalid paging is rejected.
/// </summary>
public class InvalidPagingTests
{
    /// <summary>
    /// For any limit &lt; 1 or page &lt; 0, popular and comment listing respond HTTP 400
    /// and never reach the repositories.
    /// Raw ints are folded: kind 0 = bad limit, 1 = bad page, 2 = both bad.
    /// <para>**Validates: Requirements 5.5, 6.7**</para>
    /// </summary>
    [Property(MaxTest = SmokeTests.MinIterations)]
    public bool InvalidPaging_IsRejectedWith400(int rawLimit, int rawPage, byte rawKind)
    {
        var small = (int)((uint)rawLimit % 1000);
        var smallPage = (int)((uint)rawPage % 1000);
        var kind = rawKind % 3;
        var limit = kind != 1 ? -small : small + 1;      // <= 0 when invalid
        var page = kind != 0 ? -(smallPage + 1) : smallPage; // < 0 when invalid
        var paginated = new Paginated { Limit = limit, Page = page };

        var upvoteRepo = new FakeUpvoteRepository();
        var commentRepo = new FakeCommentRepository();
        var upvotes = new UpvoteServices(upvoteRepo, new FakeThreadRepository(), new FakeAuthService(),
            NullLogger<UpvoteServices>.Instance);
        var comments = new CommentServices(commentRepo, new FakeThreadRepository(), new FakeAuthService(),
            NullLogger<CommentServices>.Instance);

        var popular = upvotes.GetPopular(paginated).GetAwaiter().GetResult();
        var listing = comments.GetByThreadId(Guid.NewGuid(), paginated).GetAwaiter().GetResult();

        return Is400(popular) && Is400(listing) && !upvoteRepo.Called && !commentRepo.Called;
    }

    private static bool Is400(IResult result) =>
        result is IStatusCodeHttpResult { StatusCode: StatusCodes.Status400BadRequest };

    private sealed class FakeUpvoteRepository : IUpvoteRepository
    {
        public bool Called { get; private set; }
        public Task Add(Guid threadId, Guid authorId) { Called = true; return Task.CompletedTask; }
        public Task Remove(Guid threadId, Guid authorId) { Called = true; return Task.CompletedTask; }
        public Task<List<PopularThread>> GetPopular(Paginated paginated)
        {
            Called = true;
            return Task.FromResult(new List<PopularThread>());
        }
    }

    private sealed class FakeCommentRepository : ICommentRepository
    {
        public bool Called { get; private set; }
        public Task<Comments?> GetById(Guid id) { Called = true; return Task.FromResult<Comments?>(null); }
        public Task<Comments> Insert(Comments comment) { Called = true; return Task.FromResult(comment); }
        public Task<List<Comments>> GetByThreadId(Guid threadId, Paginated paginated)
        {
            Called = true;
            return Task.FromResult(new List<Comments>());
        }
        public Task Delete(Guid id) { Called = true; return Task.CompletedTask; }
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

    private sealed class FakeAuthService : IAuthService
    {
        public Task<(bool, Guid)> Verify(string bearerToken) => Task.FromResult((true, Guid.NewGuid()));
    }
}
