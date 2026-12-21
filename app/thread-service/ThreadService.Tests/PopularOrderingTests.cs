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

// Feature: forum-improvements, Property 3: Popular ordering is a total order
public class PopularOrderingTests : IClassFixture<MongoFixture>
{
    private readonly MongoFixture _mongo;

    public PopularOrderingTests(MongoFixture mongo) => _mongo = mongo;

    /// <summary>Upvote counts per thread (0..6 each, 1..8 threads), so ties are frequent.</summary>
    private sealed class UpvoteCountsArb
    {
        public static Arbitrary<int[]> Counts() =>
            Gen.Choose(0, 6).ArrayOf().Where(a => a.Length is >= 1 and <= 8).ToArbitrary();
    }

    /// <summary>
    /// MongoDB.Driver 2.x serializes Guid as BSON binary subtype 3 (CSharpLegacy), whose bytes are
    /// <see cref="Guid.ToByteArray"/>. MongoDB compares them as unsigned bytes, which differs from .NET Guid order.
    /// </summary>
    private static int CompareBsonGuid(Guid a, Guid b)
    {
        var x = a.ToByteArray();
        var y = b.ToByteArray();
        for (var i = 0; i < x.Length; i++)
        {
            var c = x[i].CompareTo(y[i]);
            if (c != 0) return c;
        }
        return 0;
    }

    /// <summary>**Validates: Requirements 5.1, 5.2**</summary>
    [Property(MaxTest = SmokeTests.MinIterations, Arbitrary = new[] { typeof(UpvoteCountsArb) })]
    public async Task<bool> PopularList_IsTotalOrder_AndContainsEveryThreadOnce(int[] counts)
    {
        if (_mongo.SkipIfUnavailable()) return true;
        await _mongo.ResetAsync();

        var threads = _mongo.Database.GetCollection<Threads>(_mongo.Settings.ThreadsCollectionName);
        var repo = new UpvoteRepository(Options.Create(_mongo.Settings), NullLogger<UpvoteRepository>.Instance);

        var expectedCounts = new Dictionary<Guid, long>();
        foreach (var count in counts)
        {
            var thread = new Threads { Title = "t", Post = "p", AuthorId = Guid.NewGuid() };
            await threads.InsertOneAsync(thread);
            expectedCounts[thread.Id] = count;
            for (var i = 0; i < count; i++)
            {
                await repo.Add(thread.Id, Guid.NewGuid());
            }
        }

        var popular = await repo.GetPopular(new Paginated { Page = 0, Limit = 1000 });

        // Every thread exactly once.
        var ids = popular.Select(p => p.Thread.Id).ToList();
        if (ids.Count != expectedCounts.Count) return false;
        if (ids.Distinct().Count() != ids.Count) return false;
        if (!ids.ToHashSet().SetEquals(expectedCounts.Keys)) return false;

        // Sorted by (count desc, id asc in BSON byte order).
        for (var i = 1; i < popular.Count; i++)
        {
            var prev = popular[i - 1];
            var cur = popular[i];
            if (prev.Popularity < cur.Popularity) return false;
            if (prev.Popularity == cur.Popularity && CompareBsonGuid(prev.Thread.Id, cur.Thread.Id) >= 0) return false;
        }

        return popular.All(p => p.Popularity == expectedCounts[p.Thread.Id]);
    }
}
