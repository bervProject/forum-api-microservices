using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using ThreadService.Model;
using ThreadService.Repository;
using ThreadService.Services;
using ThreadService.Tests.Helpers;
using Xunit;

namespace ThreadService.Tests;

/// <summary>
/// Example-based tests: 401/403/404 responses, cross-thread ReplyId rejection, search with author data.
/// **Validates: Requirements 3.1, 3.2, 3.4, 4.3, 4.4, 6.3, 6.4, 6.6, 6.9**
/// </summary>
public class ExampleTests : IClassFixture<MongoFixture>
{
    private readonly MongoFixture _mongo;
    public ExampleTests(MongoFixture mongo) => _mongo = mongo;

    private sealed class FakeAuth : IAuthService
    {
        private readonly bool _ok;
        private readonly Guid _userId;
        public FakeAuth(bool ok, Guid userId) { _ok = ok; _userId = userId; }
        public Task<(bool, Guid)> Verify(string bearerToken) => Task.FromResult((_ok, _ok ? _userId : Guid.Empty));
    }

    private sealed class FakeUpvoteRepo : IUpvoteRepository
    {
        public int Calls { get; private set; }
        public Task Add(Guid threadId, Guid authorId) { Calls++; return Task.CompletedTask; }
        public Task Remove(Guid threadId, Guid authorId) { Calls++; return Task.CompletedTask; }
        public Task<List<PopularThread>> GetPopular(Paginated paginated) => Task.FromResult(new List<PopularThread>());
    }

    private sealed class FakeCommentRepo : ICommentRepository
    {
        public Dictionary<Guid, Comments> Items { get; } = new();
        public Task<Comments?> GetById(Guid id) => Task.FromResult(Items.TryGetValue(id, out var c) ? c : null);
        public Task<Comments> Insert(Comments comment)
        {
            if (comment.Id == Guid.Empty) comment.Id = Guid.NewGuid();
            Items[comment.Id] = comment;
            return Task.FromResult(comment);
        }
        public Task<List<Comments>> GetByThreadId(Guid threadId, Paginated paginated) =>
            Task.FromResult(Items.Values.Where(c => c.ThreadId == threadId).ToList());
        public Task Delete(Guid id) { Items.Remove(id); return Task.CompletedTask; }
    }

    private static int? Status(IResult result) => (result as IStatusCodeHttpResult)?.StatusCode;
    private static HttpRequest Request() => new DefaultHttpContext().Request;

    private static async Task<(Guid ThreadId, InMemoryThreadRepository Threads)> ThreadWithRepo()
    {
        var threads = new InMemoryThreadRepository();
        var t = await threads.Insert(new Threads { Title = "t", Post = "p", AuthorId = Guid.NewGuid() });
        return (t!.Id, threads);
    }

    private static UpvoteServices UpvoteSvc(IThreadRepository threads, FakeUpvoteRepo repo, bool authOk) =>
        new(repo, threads, new FakeAuth(authOk, Guid.NewGuid()), NullLogger<UpvoteServices>.Instance);

    private static CommentServices CommentSvc(IThreadRepository threads, ICommentRepository repo, bool authOk, Guid? userId = null) =>
        new(repo, threads, new FakeAuth(authOk, userId ?? Guid.NewGuid()), NullLogger<CommentServices>.Instance);

    [Fact]
    public async Task Upvote_Add_And_Remove_WithoutValidToken_Return401()
    {
        var (threadId, threads) = await ThreadWithRepo();
        var repo = new FakeUpvoteRepo();
        var svc = UpvoteSvc(threads, repo, authOk: false);
        Assert.Equal(401, Status(await svc.Add(threadId, Request())));
        Assert.Equal(401, Status(await svc.Remove(threadId, Request())));
        Assert.Equal(0, repo.Calls);
    }

    [Fact]
    public async Task Upvote_Add_And_Remove_UnknownThread_Return404()
    {
        var (_, threads) = await ThreadWithRepo();
        var repo = new FakeUpvoteRepo();
        var svc = UpvoteSvc(threads, repo, authOk: true);
        Assert.Equal(404, Status(await svc.Add(Guid.NewGuid(), Request())));
        Assert.Equal(404, Status(await svc.Remove(Guid.NewGuid(), Request())));
        Assert.Equal(0, repo.Calls);
    }

    [Fact]
    public async Task Comment_Insert_WithoutValidToken_Returns401()
    {
        var (threadId, threads) = await ThreadWithRepo();
        var repo = new FakeCommentRepo();
        var result = await CommentSvc(threads, repo, authOk: false)
            .Insert(threadId, new Comments { Comment = "hi" }, Request());
        Assert.Equal(401, Status(result));
        Assert.Empty(repo.Items);
    }

    [Fact]
    public async Task Comment_Insert_UnknownThread_Returns404()
    {
        var (_, threads) = await ThreadWithRepo();
        var repo = new FakeCommentRepo();
        var result = await CommentSvc(threads, repo, authOk: true)
            .Insert(Guid.NewGuid(), new Comments { Comment = "hi" }, Request());
        Assert.Equal(404, Status(result));
        Assert.Empty(repo.Items);
    }

    [Fact]
    public async Task Comment_List_UnknownThread_Returns404()
    {
        var (_, threads) = await ThreadWithRepo();
        var result = await CommentSvc(threads, new FakeCommentRepo(), authOk: true)
            .GetByThreadId(Guid.NewGuid(), new Paginated { Page = 0, Limit = 10 });
        Assert.Equal(404, Status(result));
    }

    [Fact]
    public async Task Comment_Delete_WithoutValidToken_Returns401()
    {
        var (threadId, threads) = await ThreadWithRepo();
        var repo = new FakeCommentRepo();
        var existing = await repo.Insert(new Comments { Comment = "c", ThreadId = threadId, AuthorId = Guid.NewGuid() });
        var result = await CommentSvc(threads, repo, authOk: false).Delete(threadId, existing.Id, Request());
        Assert.Equal(401, Status(result));
        Assert.Contains(existing.Id, repo.Items.Keys);
    }

    [Fact]
    public async Task Comment_Delete_UnknownComment_Returns404()
    {
        var (threadId, threads) = await ThreadWithRepo();
        var result = await CommentSvc(threads, new FakeCommentRepo(), authOk: true)
            .Delete(threadId, Guid.NewGuid(), Request());
        Assert.Equal(404, Status(result));
    }

    [Fact]
    public async Task Comment_Delete_OtherUsersComment_Returns403AndKeepsComment()
    {
        var (threadId, threads) = await ThreadWithRepo();
        var repo = new FakeCommentRepo();
        var existing = await repo.Insert(new Comments { Comment = "c", ThreadId = threadId, AuthorId = Guid.NewGuid() });
        var result = await CommentSvc(threads, repo, authOk: true, userId: Guid.NewGuid())
            .Delete(threadId, existing.Id, Request());
        Assert.Equal(403, Status(result));
        Assert.Contains(existing.Id, repo.Items.Keys);
    }

    [Fact]
    public async Task Comment_Delete_OwnComment_Returns200AndRemoves()
    {
        var (threadId, threads) = await ThreadWithRepo();
        var repo = new FakeCommentRepo();
        var owner = Guid.NewGuid();
        var existing = await repo.Insert(new Comments { Comment = "c", ThreadId = threadId, AuthorId = owner });
        var result = await CommentSvc(threads, repo, authOk: true, userId: owner)
            .Delete(threadId, existing.Id, Request());
        Assert.Equal(200, Status(result));
        Assert.Empty(repo.Items);
    }

    [Fact]
    public async Task Comment_Insert_ReplyToCommentOfOtherThread_Returns400()
    {
        var (threadA, threads) = await ThreadWithRepo();
        var threadB = (await threads.Insert(new Threads { Title = "b", Post = "b", AuthorId = Guid.NewGuid() }))!.Id;
        var repo = new FakeCommentRepo();
        var parent = await repo.Insert(new Comments { Comment = "parent", ThreadId = threadB, AuthorId = Guid.NewGuid() });
        var result = await CommentSvc(threads, repo, authOk: true)
            .Insert(threadA, new Comments { Comment = "reply", ReplyId = parent.Id }, Request());
        Assert.Equal(400, Status(result));
        Assert.Single(repo.Items);
    }

    [Fact]
    public async Task Comment_Insert_ReplyToCommentOfSameThread_Returns200()
    {
        var (threadId, threads) = await ThreadWithRepo();
        var repo = new FakeCommentRepo();
        var parent = await repo.Insert(new Comments { Comment = "parent", ThreadId = threadId, AuthorId = Guid.NewGuid() });
        var result = await CommentSvc(threads, repo, authOk: true)
            .Insert(threadId, new Comments { Comment = "reply", ReplyId = parent.Id }, Request());
        Assert.Equal(200, Status(result));
        Assert.Equal(2, repo.Items.Count);
    }

    [Fact]
    public async Task Search_MatchesCaseInsensitively_AndPopulatesAuthor()
    {
        if (_mongo.SkipIfUnavailable()) return;
        await _mongo.ResetAsync();

        var db = _mongo.Database;
        var users = db.GetCollection<Users>(_mongo.Settings.UsersCollectionName);
        var threads = db.GetCollection<Threads>(_mongo.Settings.ThreadsCollectionName);
        await threads.Indexes.CreateOneAsync(new CreateIndexModel<Threads>(
            Builders<Threads>.IndexKeys.Text(t => t.Title).Text(t => t.Post)));

        var author = new Users { Id = Guid.NewGuid(), Name = "Alice", Email = "alice@example.com" };
        await users.InsertOneAsync(author);
        var match = new Threads { Id = Guid.NewGuid(), Title = "Learning Kubernetes", Post = "intro", AuthorId = author.Id };
        var other = new Threads { Id = Guid.NewGuid(), Title = "Cooking", Post = "pasta", AuthorId = author.Id };
        await threads.InsertManyAsync(new[] { match, other });

        var repo = new ThreadRepository(Options.Create(_mongo.Settings), NullLogger<ThreadRepository>.Instance);
        var svc = new ThreadServices(repo, new FakeAuth(true, author.Id), NullLogger<ThreadServices>.Instance);

        var result = await svc.SearchThreads("KUBERNETES");
        var ok = Assert.IsType<Ok<List<Threads>>>(result);
        var found = Assert.Single(ok.Value!);
        Assert.Equal(match.Id, found.Id);
        Assert.NotNull(found.User);
        Assert.Equal(author.Id, found.User!.Id);
        Assert.Equal("Alice", found.User.Name);
    }
}
