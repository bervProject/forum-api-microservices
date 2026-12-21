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
/// Feature: forum-improvements, Property 4: Popular pagination partitions the list.
/// Runs against the Mongo-backed <see cref="UpvoteRepository"/>.
/// </summary>
public class PopularPaginationTests : IClassFixture<MongoFixture>
{
    private readonly MongoFixture _mongo;

    public PopularPaginationTests(MongoFixture mongo) => _mongo = mongo;

    /// <summary>
    /// For any valid limit and any set of threads with upvotes, each page has at most
    /// <c>limit</c> items and pages 0..n concatenate to the full popular list.
    /// Raw inputs are folded into small ranges: up to 8 threads with 0..5 upvotes each, limit 1..6.
    /// <para>**Validates: Requirements 5.3**</para>
    /// </summary>
    [Property(MaxTest = SmokeTests.MinIterations)]
    public bool PopularPagination_PartitionsTheFullList(int[] rawCounts, int rawLimit)
    {
        if (_mongo.SkipIfUnavailable()) return true;

        var counts = (rawCounts ?? Array.Empty<int>()).Take(8).Select(c => (int)((uint)c % 6)).ToArray();
        var limit = (int)((uint)rawLimit % 6) + 1;

        _mongo.ResetAsync().GetAwaiter().GetResult();
        var repo = new UpvoteRepository(Options.Create(_mongo.Settings), NullLogger<UpvoteRepository>.Instance);
        var threads = _mongo.Database.GetCollection<Threads>(_mongo.Settings.ThreadsCollectionName);

        for (var i = 0; i < counts.Length; i++)
        {
            var thread = new Threads { Id = Guid.NewGuid(), Title = $"t{i}", Post = $"p{i}", AuthorId = Guid.NewGuid() };
            threads.InsertOne(thread);
            for (var u = 0; u < counts[i]; u++)
                repo.Add(thread.Id, Guid.NewGuid()).GetAwaiter().GetResult();
        }

        // Full list: one page large enough to hold every thread.
        var full = repo.GetPopular(new Paginated { Page = 0, Limit = 1000 }).GetAwaiter().GetResult();

        var concatenated = new List<PopularThread>();
        var pageCount = counts.Length / limit + 2; // includes at least one trailing (empty) page
        for (var page = 0; page < pageCount; page++)
        {
            var items = repo.GetPopular(new Paginated { Page = page, Limit = limit }).GetAwaiter().GetResult();
            if (items.Count > limit) return false;
            concatenated.AddRange(items);
        }

        return full.Count == counts.Length
            && concatenated.Select(x => (x.Thread.Id, x.Popularity))
                .SequenceEqual(full.Select(x => (x.Thread.Id, x.Popularity)));
    }
}
