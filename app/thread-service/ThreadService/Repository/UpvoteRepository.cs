namespace ThreadService.Repository;

using Microsoft.Extensions.Options;

using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;

using ThreadService.Model;

public class UpvoteRepository : IUpvoteRepository
{
    private readonly IMongoCollection<Users> _usersCollection;
    private readonly IMongoCollection<Threads> _threadsCollection;
    private readonly IMongoCollection<ThreadUpvotes> _upvotesCollection;
    private readonly string _threadsCollectionName;
    private readonly ILogger<UpvoteRepository> _logger;

    private class RankedThread
    {
        [BsonId]
        public Guid ThreadId { get; set; }
        [BsonElement("count")]
        public long Count { get; set; }
    }

    public UpvoteRepository(IOptions<ForumApiDatabaseSettings> forumApiDatabaseSettings, ILogger<UpvoteRepository> logger)
    {
        _logger = logger;
        var settings = forumApiDatabaseSettings.Value;
        var mongoClient = new MongoClient(settings.ConnectionString);
        var mongoDatabase = mongoClient.GetDatabase(settings.DatabaseName);
        _threadsCollectionName = settings.ThreadsCollectionName;
        _usersCollection = mongoDatabase.GetCollection<Users>(settings.UsersCollectionName);
        _threadsCollection = mongoDatabase.GetCollection<Threads>(settings.ThreadsCollectionName);
        _upvotesCollection = mongoDatabase.GetCollection<ThreadUpvotes>(settings.ThreadUpvotesCollectionName);
    }

    public async Task Add(Guid threadId, Guid authorId)
    {
        var filter = Builders<ThreadUpvotes>.Filter.Where(x => x.ThreadId == threadId && x.AuthorId == authorId);
        var update = Builders<ThreadUpvotes>.Update
            .SetOnInsert(x => x.Id, Guid.NewGuid());
        try
        {
            await _upvotesCollection.UpdateOneAsync(filter, update, new UpdateOptions { IsUpsert = true });
        }
        catch (MongoCommandException ex) when (ex.Code == 11000)
        {
            // Concurrent identical upsert hit the unique (ThreadId, AuthorId) index: the upvote exists.
            _logger.LogDebug(ex, "Duplicate upvote ignored.");
        }
        catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            _logger.LogDebug(ex, "Duplicate upvote ignored.");
        }
    }

    public async Task Remove(Guid threadId, Guid authorId)
    {
        await _upvotesCollection.DeleteManyAsync(x => x.ThreadId == threadId && x.AuthorId == authorId);
    }

    public async Task<List<PopularThread>> GetPopular(Paginated paginated)
    {
        var skip = (long)paginated.Page * paginated.Limit;
        var limit = paginated.Limit;

        // Ranked threads: upvote count per existing thread, (count desc, id asc).
        var rankedPipeline = new[]
        {
            new BsonDocument("$group", new BsonDocument { { "_id", "$ThreadId" }, { "count", new BsonDocument("$sum", 1) } }),
            new BsonDocument("$lookup", new BsonDocument
            {
                { "from", _threadsCollectionName }, { "localField", "_id" }, { "foreignField", "_id" }, { "as", "thread" },
            }),
            new BsonDocument("$match", new BsonDocument("thread", new BsonDocument("$ne", new BsonArray()))),
            new BsonDocument("$project", new BsonDocument { { "_id", 1 }, { "count", 1 } }),
            new BsonDocument("$sort", new BsonDocument { { "count", -1 }, { "_id", 1 } }),
        };

        var pageIds = new List<Guid>();
        var counts = new Dictionary<Guid, long>();

        var rankedPage = await _upvotesCollection.Aggregate<RankedThread>(
            rankedPipeline
                .Append(new BsonDocument("$skip", skip))
                .Append(new BsonDocument("$limit", limit))
                .ToArray())
            .ToListAsync();
        foreach (var r in rankedPage)
        {
            pageIds.Add(r.ThreadId);
            counts[r.ThreadId] = r.Count;
        }

        var remaining = limit - rankedPage.Count;
        if (remaining > 0)
        {
            // Page reaches past the ranked set: append zero-upvote threads ordered by id.
            var rankedIds = (await _upvotesCollection.Aggregate<RankedThread>(rankedPipeline).ToListAsync())
                .Select(x => x.ThreadId)
                .ToList();
            var zeroSkip = Math.Max(0, skip - rankedIds.Count);
            var zeroFilter = Builders<Threads>.Filter.Nin(x => x.Id, rankedIds);
            var zeroThreads = await _threadsCollection.Find(zeroFilter)
                .SortBy(x => x.Id)
                .Skip((int)Math.Min(zeroSkip, int.MaxValue))
                .Limit(remaining)
                .Project(x => x.Id)
                .ToListAsync();
            foreach (var id in zeroThreads)
            {
                pageIds.Add(id);
                counts[id] = 0;
            }
        }

        if (pageIds.Count == 0)
        {
            return new List<PopularThread>();
        }

        var threads = await _threadsCollection.Find(Builders<Threads>.Filter.In(x => x.Id, pageIds)).ToListAsync();
        var authorIds = threads.Select(x => x.AuthorId).Distinct().ToList();
        var users = await _usersCollection.Find(Builders<Users>.Filter.In(x => x.Id, authorIds)).ToListAsync();
        var byId = threads.ToDictionary(x => x.Id);

        var result = new List<PopularThread>(pageIds.Count);
        foreach (var id in pageIds)
        {
            if (!byId.TryGetValue(id, out var thread))
            {
                continue;
            }
            thread.User = users.Find(u => u.Id == thread.AuthorId);
            result.Add(new PopularThread { Thread = thread, Popularity = counts[id] });
        }
        return result;
    }
}
