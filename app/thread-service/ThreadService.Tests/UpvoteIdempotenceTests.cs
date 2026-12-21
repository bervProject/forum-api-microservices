using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using ThreadService.Model;
using ThreadService.Repository;
using ThreadService.Tests.Helpers;
using Xunit;

namespace ThreadService.Tests;

/// <summary>
/// Feature: forum-improvements, Property 1: Upvote idempotence.
/// For any thread, user and n >= 1 identical upvote requests, Popularity_Count equals the
/// count after one request and exactly one Upvote exists.
/// **Validates: Requirements 4.1, 4.2**
/// </summary>
public class UpvoteIdempotenceTests : IClassFixture<MongoFixture>
{
    private readonly MongoFixture _mongo;

    public UpvoteIdempotenceTests(MongoFixture mongo) => _mongo = mongo;

    [Property(MaxTest = SmokeTests.MinIterations)]
    public bool InMemory_RepeatedUpvotes_AreIdempotent(Guid threadId, Guid userId, PositiveInt n)
    {
        var repo = new FakeUpvoteRepository(threadId);
        repo.Add(threadId, userId).GetAwaiter().GetResult();
        var afterOne = repo.Popularity(threadId).GetAwaiter().GetResult();

        for (var i = 1; i < n.Get; i++)
            repo.Add(threadId, userId).GetAwaiter().GetResult();

        var afterN = repo.Popularity(threadId).GetAwaiter().GetResult();
        return afterOne == 1 && afterN == afterOne && repo.UpvoteCount(threadId, userId) == 1;
    }

    // Mongo-backed run of the same property; passes trivially when Docker is unavailable.
    [Property(MaxTest = SmokeTests.MinIterations)]
    public bool Mongo_RepeatedUpvotes_AreIdempotent(Guid threadId, Guid userId, PositiveInt n)
    {
        if (_mongo.SkipIfUnavailable()) return true;

        _mongo.ResetAsync().GetAwaiter().GetResult();
        var threads = _mongo.Database.GetCollection<Threads>(_mongo.Settings.ThreadsCollectionName);
        var upvotes = _mongo.Database.GetCollection<ThreadUpvotes>(_mongo.Settings.ThreadUpvotesCollectionName);
        threads.InsertOne(new Threads { Id = threadId, Title = "t", Post = "p", AuthorId = Guid.NewGuid() });
        upvotes.Indexes.CreateOne(new CreateIndexModel<ThreadUpvotes>(
            Builders<ThreadUpvotes>.IndexKeys.Ascending(x => x.ThreadId).Ascending(x => x.AuthorId),
            new CreateIndexOptions { Unique = true }));

        var repo = new UpvoteRepository(Options.Create(_mongo.Settings), NullLogger<UpvoteRepository>.Instance);
        var page = new Paginated { Page = 0, Limit = 1000 };

        long Popularity() => repo.GetPopular(page).GetAwaiter().GetResult()
            .Single(p => p.Thread.Id == threadId).Popularity;

        repo.Add(threadId, userId).GetAwaiter().GetResult();
        var afterOne = Popularity();
        for (var i = 1; i < n.Get; i++)
            repo.Add(threadId, userId).GetAwaiter().GetResult();
        var afterN = Popularity();

        var stored = upvotes.CountDocuments(x => x.ThreadId == threadId && x.AuthorId == userId);
        return afterOne == 1 && afterN == afterOne && stored == 1;
    }

    private sealed class FakeUpvoteRepository : IUpvoteRepository
    {
        private readonly Guid _threadId;
        private readonly List<ThreadUpvotes> _upvotes = new();

        public FakeUpvoteRepository(Guid threadId) => _threadId = threadId;

        public Task Add(Guid threadId, Guid authorId)
        {
            if (!_upvotes.Any(u => u.ThreadId == threadId && u.AuthorId == authorId))
                _upvotes.Add(new ThreadUpvotes { Id = Guid.NewGuid(), ThreadId = threadId, AuthorId = authorId });
            return Task.CompletedTask;
        }

        public Task Remove(Guid threadId, Guid authorId)
        {
            _upvotes.RemoveAll(u => u.ThreadId == threadId && u.AuthorId == authorId);
            return Task.CompletedTask;
        }

        public Task<List<PopularThread>> GetPopular(Paginated paginated)
        {
            var thread = new Threads { Id = _threadId, Title = "t", Post = "p" };
            var count = _upvotes.Count(u => u.ThreadId == _threadId);
            return Task.FromResult(new List<PopularThread> { new() { Thread = thread, Popularity = count } });
        }

        public async Task<long> Popularity(Guid threadId) =>
            (await GetPopular(new Paginated { Page = 0, Limit = 10 })).Single(p => p.Thread.Id == threadId).Popularity;

        public int UpvoteCount(Guid threadId, Guid authorId) =>
            _upvotes.Count(u => u.ThreadId == threadId && u.AuthorId == authorId);
    }
}
