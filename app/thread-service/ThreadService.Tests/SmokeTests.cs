using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using ThreadService.Model;
using ThreadService.Tests.Helpers;
using Xunit;

namespace ThreadService.Tests;

public class SmokeTests
{
    /// <summary>Shared FsCheck configuration: at least 100 iterations per property.</summary>
    public const int MinIterations = 100;

    [Fact]
    public async Task InMemoryThreadRepository_InsertThenGet_ReturnsThread()
    {
        var repo = new InMemoryThreadRepository();
        var thread = await repo.Insert(new Threads { Title = "t", Post = "p", AuthorId = Guid.NewGuid() });
        Assert.NotNull(thread);
        Assert.True(await repo.Exists(thread!.Id));
    }

    [Property(MaxTest = MinIterations)]
    public bool FsCheck_IsWired(int a, int b) => a + b == b + a;
}
