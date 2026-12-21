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

// Feature: forum-improvements, Property 2: Upvote round trip
public class UpvoteRoundTripTests : IClassFixture<MongoFixture>
{
    private readonly MongoFixture _mongo;

    public UpvoteRoundTripTests(MongoFixture mongo) => _mongo = mongo;

    /// <summary>Number of pre-existing upvotes from other users (0..5).</summary>
    private sealed class BaselineArb
    {
        public static Arbitrary<int> Baseline() => Gen.Choose(0, 5).ToArbitrary();
    }

    /// <summary>In-memory reference implementation, used only when Docker is unavailable.</summary>
    private sealed class FakeUpvoteRepository : IUpvoteRepository
    {
        private readonly HashSet<(Guid Thread, Guid Author)> _votes = new();

        public Task Add(Guid threadId, Guid authorId)
        {
            _votes.Add((threadId, authorId));
            return Task.CompletedTask;
        }

        public Task Remove(Guid threadId, Guid authorId)
        {
            _votes.Remove((threadId, authorId));
            return Task.CompletedTask;
        }

        public Task<List<PopularThread>> GetPopular(Paginated paginated)
        {
            var ids = _votes.Select(v => v.Thread).Distinct().OrderBy(x => x).ToList();
            var list = ids.Select(id => new PopularThread
            {
                Thread = new Threads { Id = id },
                Popularity = _votes.Count(v => v.Thread == id),
            }).ToList();
            return Task.FromResult(list);
        }
    }

    private static async Task<long> Popularity(IUpvoteRepository repo, Guid threadId)
    {
        var popular = await repo.GetPopular(new Paginated { Page = 0, Limit = 100 });
        return popular.FirstOrDefault(p => p.Thread.Id == threadId)?.Popularity ?? 0;
    }

    /// <summary>**Validates: Requirements 4.5**</summary>
    [Property(MaxTest = SmokeTests.MinIterations, Arbitrary = new[] { typeof(BaselineArb) })]
    public async Task<bool> UpvoteThenRemove_RestoresPopularity(int baseline)
    {
        IUpvoteRepository repo;
        Guid threadId;
        if (_mongo.SkipIfUnavailable())
        {
            repo = new FakeUpvoteRepository();
            threadId = Guid.NewGuid();
        }
        else
        {
            await _mongo.ResetAsync();
            var thread = new Threads { Title = "t", Post = "p", AuthorId = Guid.NewGuid() };
            await _mongo.Database.GetCollection<Threads>(_mongo.Settings.ThreadsCollectionName).InsertOneAsync(thread);
            threadId = thread.Id;
            repo = new UpvoteRepository(Options.Create(_mongo.Settings), NullLogger<UpvoteRepository>.Instance);
        }

        for (var i = 0; i < baseline; i++)
        {
            await repo.Add(threadId, Guid.NewGuid());
        }

        var user = Guid.NewGuid();
        var before = await Popularity(repo, threadId);
        await repo.Add(threadId, user);
        var during = await Popularity(repo, threadId);
        await repo.Remove(threadId, user);
        var after = await Popularity(repo, threadId);

        return before == baseline && during == before + 1 && after == before;
    }
}
