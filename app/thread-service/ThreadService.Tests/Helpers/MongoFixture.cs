using MongoDB.Driver;
using Testcontainers.MongoDb;
using ThreadService.Model;
using Xunit;

namespace ThreadService.Tests.Helpers;

/// <summary>
/// Starts a throwaway MongoDB container for repository integration tests.
/// Use via <c>IClassFixture&lt;MongoFixture&gt;</c>. If Docker is unavailable,
/// <see cref="IsAvailable"/> is false and tests should return early (see <see cref="SkipIfUnavailable"/>).
/// </summary>
public sealed class MongoFixture : IAsyncLifetime
{
    private MongoDbContainer? _container;

    public bool IsAvailable { get; private set; }
    public string? UnavailableReason { get; private set; }
    public IMongoDatabase Database { get; private set; } = null!;
    public ForumApiDatabaseSettings Settings { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        try
        {
            _container = new MongoDbBuilder().WithImage("mongo:7").Build();
            await _container.StartAsync();
        }
        catch (Exception ex)
        {
            UnavailableReason = ex.Message;
            return;
        }

        Settings = new ForumApiDatabaseSettings
        {
            ConnectionString = _container.GetConnectionString(),
            DatabaseName = "forum-tests",
            UsersCollectionName = "Users",
            ThreadsCollectionName = "Threads",
            CommentsCollectionName = "Comments",
            ThreadUpvotesCollectionName = "ThreadUpvotes",
        };
        Database = new MongoClient(Settings.ConnectionString).GetDatabase(Settings.DatabaseName);
        IsAvailable = true;
    }

    /// <summary>Drops all collections so each test/iteration starts clean.</summary>
    public async Task ResetAsync()
    {
        if (!IsAvailable) return;
        foreach (var name in await (await Database.ListCollectionNamesAsync()).ToListAsync())
            await Database.DropCollectionAsync(name);
    }

    /// <summary>Returns true (and the test should return) when Docker is not available.</summary>
    public bool SkipIfUnavailable() => !IsAvailable;

    public async Task DisposeAsync()
    {
        if (_container is not null) await _container.DisposeAsync();
    }
}
