using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using ThreadService.Model;
using ThreadService.Repository;
using ThreadService.Services;

namespace ThreadService.Tests;

// Feature: forum-improvements, Property 10: Blank search keywords are rejected
public class BlankSearchKeywordTests
{
    private static readonly char[] WhitespaceChars = { ' ', '\t', '\n', '\r', '\v', '\f', '\u00A0', '\u2003', '\u3000' };

    private sealed class BlankKeywordArb
    {
        public static Arbitrary<string?> Keyword()
        {
            var whitespace = Gen.Choose(0, 20)
                .SelectMany(len => Gen.ArrayOf(Gen.Elements(WhitespaceChars), len))
                .Select(chars => (string?)new string(chars));
            return Gen.OneOf(Gen.Constant<string?>(null), whitespace).ToArbitrary();
        }
    }

    private sealed class FakeThreadRepository : IThreadRepository
    {
        public int SearchCalls { get; private set; }

        public Task<List<Threads>> SearchThreads(string keyword)
        {
            SearchCalls++;
            return Task.FromResult(new List<Threads>());
        }

        public Task<List<Threads>> GetThreads(Paginated paginated) => Task.FromResult(new List<Threads>());
        public Task<Threads?> GetThreadById(Guid id) => Task.FromResult<Threads?>(null);
        public Task<List<Threads>> GetThreadsByUserId(Guid userId) => Task.FromResult(new List<Threads>());
        public Task<Threads?> Insert(Threads thread) => Task.FromResult<Threads?>(thread);
        public Task<Threads?> Update(Guid id, Threads thread) => Task.FromResult<Threads?>(thread);
        public Task Delete(Guid id) => Task.CompletedTask;
        public Task<bool> Exists(Guid id) => Task.FromResult(false);
    }

    private sealed class FakeAuthService : IAuthService
    {
        public Task<(bool, Guid)> Verify(string bearerToken) => Task.FromResult((false, Guid.Empty));
    }

    /// <summary>**Validates: Requirements 3.3**</summary>
    [Property(MaxTest = SmokeTests.MinIterations, Arbitrary = new[] { typeof(BlankKeywordArb) })]
    public async Task<bool> BlankKeyword_ReturnsBadRequest(string? keyword)
    {
        var repo = new FakeThreadRepository();
        var service = new ThreadServices(repo, new FakeAuthService(), NullLogger<ThreadServices>.Instance);

        var result = await service.SearchThreads(keyword);

        return result is IStatusCodeHttpResult { StatusCode: StatusCodes.Status400BadRequest }
            && repo.SearchCalls == 0;
    }
}
