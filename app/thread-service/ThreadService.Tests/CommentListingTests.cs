using FsCheck.Xunit;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ThreadService.Model;
using ThreadService.Repository;
using ThreadService.Tests.Helpers;
using Xunit;

namespace ThreadService.Tests;

/// <summary>
/// Feature: forum-improvements, Property 9: Comment listing is scoped to the thread and partitioned by pages.
/// Runs against the Mongo-backed <see cref="CommentRepository"/>.
/// </summary>
public class CommentListingTests : IClassFixture<MongoFixture>
{
    private readonly MongoFixture _mongo;

    public CommentListingTests(MongoFixture mongo) => _mongo = mongo;

    /// <summary>
    /// For any set of comments spread over up to 3 threads and any valid limit, listing a thread
    /// returns only that thread's comments, and pages 0..n concatenate to all of them (no loss, no duplicates).
    /// Raw inputs are folded into small ranges: up to 15 comments, limit 1..6.
    /// <para>**Validates: Requirements 6.7**</para>
    /// </summary>
    [Property(MaxTest = SmokeTests.MinIterations)]
    public bool CommentListing_IsScopedToThreadAndPartitionedByPages(int[] rawThreadIdx, int rawLimit)
    {
        if (_mongo.SkipIfUnavailable()) return true;

        var assignments = (rawThreadIdx ?? Array.Empty<int>()).Take(15).Select(i => (int)((uint)i % 3)).ToArray();
        var limit = (int)((uint)rawLimit % 6) + 1;

        _mongo.ResetAsync().GetAwaiter().GetResult();
        var repo = new CommentRepository(Options.Create(_mongo.Settings), NullLogger<CommentRepository>.Instance);
        var threadIds = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };

        var expectedByThread = threadIds.ToDictionary(t => t, _ => new HashSet<Guid>());
        for (var i = 0; i < assignments.Length; i++)
        {
            var threadId = threadIds[assignments[i]];
            var comment = repo.Insert(new Comments
            {
                Id = Guid.NewGuid(),
                Comment = $"c{i}",
                ThreadId = threadId,
                AuthorId = Guid.NewGuid(),
            }).GetAwaiter().GetResult();
            expectedByThread[threadId].Add(comment.Id);
        }

        foreach (var threadId in threadIds)
        {
            var expected = expectedByThread[threadId];
            var concatenated = new List<Comments>();
            var pageCount = expected.Count / limit + 2; // includes at least one trailing (empty) page
            for (var page = 0; page < pageCount; page++)
            {
                var items = repo.GetByThreadId(threadId, new Paginated { Page = page, Limit = limit }).GetAwaiter().GetResult();
                if (items.Count > limit) return false;
                concatenated.AddRange(items);
            }

            if (concatenated.Any(c => c.ThreadId != threadId)) return false;
            if (concatenated.Count != expected.Count) return false;
            if (!concatenated.Select(c => c.Id).ToHashSet().SetEquals(expected)) return false;
        }

        return true;
    }
}
