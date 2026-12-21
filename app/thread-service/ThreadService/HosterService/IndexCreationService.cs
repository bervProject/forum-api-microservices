namespace ThreadService.HostedServices;

using System.Text.Json;


using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using MongoDB.Driver;

using Newtonsoft.Json;


using Redis.OM;

using ThreadService.Model;

public class IndexCreationService : IHostedService
{
    private readonly IMongoCollection<Threads> _threadsCollection;
    private readonly IMongoCollection<ThreadUpvotes> _threadUpvotesCollection;
    private readonly IMongoCollection<Comments> _commentsCollection;
    private readonly ILogger<IndexCreationService> _logger;

    public IndexCreationService(IOptions<ForumApiDatabaseSettings> forumApiDatabaseSettings, ILogger<IndexCreationService> logger)
    {
        _logger = logger;
        var mongoClient = new MongoClient(forumApiDatabaseSettings.Value.ConnectionString);
        var mongoDatabase = mongoClient.GetDatabase(forumApiDatabaseSettings.Value.DatabaseName);
        _threadsCollection = mongoDatabase.GetCollection<Threads>(forumApiDatabaseSettings.Value.ThreadsCollectionName);
        _threadUpvotesCollection = mongoDatabase.GetCollection<ThreadUpvotes>(forumApiDatabaseSettings.Value.ThreadUpvotesCollectionName);
        _commentsCollection = mongoDatabase.GetCollection<Comments>(forumApiDatabaseSettings.Value.CommentsCollectionName);

    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _logger.LogDebug("Create Index {}", typeof(Threads));
        var indexDefine = Builders<Threads>.IndexKeys.Text(indexKey => indexKey.Title).Text(indexKey => indexKey.Post);
        var result = await _threadsCollection.Indexes.CreateOneAsync(new CreateIndexModel<Threads>(indexDefine));
        _logger.LogDebug("Create Index for: {}. Result: {}", typeof(Threads), result);

        var uniqueUpvoteIndex = new CreateIndexModel<ThreadUpvotes>(
            Builders<ThreadUpvotes>.IndexKeys.Ascending(u => u.ThreadId).Ascending(u => u.AuthorId),
            new CreateIndexOptions { Unique = true });
        result = await _threadUpvotesCollection.Indexes.CreateOneAsync(uniqueUpvoteIndex, cancellationToken: cancellationToken);
        _logger.LogDebug("Create unique Index for: {}. Result: {}", typeof(ThreadUpvotes), result);

        var upvoteThreadIdIndex = new CreateIndexModel<ThreadUpvotes>(Builders<ThreadUpvotes>.IndexKeys.Ascending(u => u.ThreadId));
        result = await _threadUpvotesCollection.Indexes.CreateOneAsync(upvoteThreadIdIndex, cancellationToken: cancellationToken);
        _logger.LogDebug("Create ThreadId Index for: {}. Result: {}", typeof(ThreadUpvotes), result);

        var commentThreadIdIndex = new CreateIndexModel<Comments>(Builders<Comments>.IndexKeys.Ascending(c => c.ThreadId));
        result = await _commentsCollection.Indexes.CreateOneAsync(commentThreadIdIndex, cancellationToken: cancellationToken);
        _logger.LogDebug("Create ThreadId Index for: {}. Result: {}", typeof(Comments), result);
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}