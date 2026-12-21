using FsCheck.Xunit;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Logging.Abstractions;
using ThreadService.Model;
using ThreadService.Repository;
using ThreadService.Services;
using Xunit;

namespace ThreadService.Tests;

/// <summary>
/// Feature: forum-improvements, Property 8: Blank comments are rejected.
/// For any comment text that is null, empty, or whitespace only, comment creation
/// responds with HTTP 400 and stores nothing.
/// **Validates: Requirements 6.5**
/// </summary>
public class BlankCommentTests
{
    private static readonly char[] Whitespace = { ' ', '\t', '\n', '\r', '\v', '\f', '\u00A0', '\u2003', '\u3000' };

    [Property(MaxTest = SmokeTests.MinIterations)]
    public bool BlankComment_IsRejectedWith400_AndNothingStored(Guid threadId, Guid userId, bool useNull, int[] picks)
    {
        string? text = useNull
            ? null
            : new string(picks.Select(p => Whitespace[(int)((uint)p % (uint)Whitespace.Length)]).ToArray());

        var comments = new FakeCommentRepository();
        var service = new CommentServices(
            comments, new FakeThreadRepository(), new FakeAuthService(userId),
            NullLogger<CommentServices>.Instance);
        var http = new DefaultHttpContext();
        http.Request.Headers.Authorization = "Bearer token";

        var result = service.Insert(threadId, new Comments { Comment = text }, http.Request)
            .GetAwaiter().GetResult();

        return result is IStatusCodeHttpResult { StatusCode: StatusCodes.Status400BadRequest }
            && comments.InsertCount == 0;
    }

    private sealed class FakeAuthService : IAuthService
    {
        private readonly Guid _userId;
        public FakeAuthService(Guid userId) => _userId = userId;
        public Task<(bool, Guid)> Verify(string bearerToken) => Task.FromResult((true, _userId));
    }

    private sealed class FakeThreadRepository : IThreadRepository
    {
        public Task<List<Threads>> GetThreads(Paginated paginated) => throw new NotSupportedException();
        public Task<List<Threads>> SearchThreads(string keyword) => throw new NotSupportedException();
        public Task<Threads?> GetThreadById(Guid id) => throw new NotSupportedException();
        public Task<List<Threads>> GetThreadsByUserId(Guid userId) => throw new NotSupportedException();
        public Task<Threads?> Insert(Threads thread) => throw new NotSupportedException();
        public Task<Threads?> Update(Guid id, Threads thread) => throw new NotSupportedException();
        public Task Delete(Guid id) => throw new NotSupportedException();
        public Task<bool> Exists(Guid id) => Task.FromResult(true);
    }

    private sealed class FakeCommentRepository : ICommentRepository
    {
        public int InsertCount { get; private set; }
        public Task<Comments?> GetById(Guid id) => Task.FromResult<Comments?>(null);
        public Task<Comments> Insert(Comments comment)
        {
            InsertCount++;
            return Task.FromResult(comment);
        }
        public Task<List<Comments>> GetByThreadId(Guid threadId, Paginated paginated) =>
            Task.FromResult(new List<Comments>());
        public Task Delete(Guid id) => Task.CompletedTask;
    }
}
