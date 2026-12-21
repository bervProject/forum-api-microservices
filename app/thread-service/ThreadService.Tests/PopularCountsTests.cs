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

// Feature: forum-improvements, Property 5: Popular entries report correct counts
public class PopularCountsTests : IClassFixture<MongoFixture>
{
    private readonly MongoFixture _mongo;

    public PopularCountsTests(MongoFixture mongo) => _mongo = mongo;

    /// <summary>Upvote counts per thread (0..6 each, 1..6 threads).</summary>
    private sealed class UpvoteCountsArb
    {
        public static Arbitrary<int[]> Counts() =>
            Gen.Choose(0, 6).ArrayOf().Where(a => a.Length is >= 1 and <= 6).ToArbitrary();
    }

    /// <summary>**Validates: Requirements 5.4**</summary>
    [Property(MaxTest = SmokeTests.MinIterations, Arbitrary = new[] { typeof(UpvoteCountsArb) })]
    public async Task<bool> PopularEntries_PopularityEqualsStoredUpvotes(int[] counts)
    {
        if (_mongo.SkipIfUnavailable()) return true;
        await _mongo.ResetAsync();

        var threads = _mongo.Database.GetCollection<Threads>(_mongo.Settings.ThreadsCollectionName);
        var upvotes = _mongo.Database.GetCollection<ThreadUpvotes>(_mongo.Settings.ThreadUpvotesCollectionName);
        var repo = new UpvoteRepository(Options.Create(_mongo.Settings), NullLogger<UpvoteRepository>.Instance);

        var threadIds = new List<Guid>();
        foreach (var count in counts)
        {
            var thread = new Threads { Title = "t", Post = "p", AuthorId = Guid.NewGuid() };
            await threads.InsertOneAsync(thread);
            threadIds.Add(thread.Id);
            for (var i = 0; i < count; i++)
            {
                await repo.Add(thread.Id, Guid.NewGuid());
            }
        }

        var popular = await repo.GetPopular(new Paginated { Page = 0, Limit = 100 });

        foreach (var entry in popular)
        {
            var stored = await upvotes.CountDocumentsAsync(x => x.ThreadId == entry.Thread.Id);
            if (entry.Popularity != stored) return false;
        }
        return popular.Count == threadIds.Count;
    }
}
