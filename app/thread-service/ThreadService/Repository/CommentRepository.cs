namespace ThreadService.Repository;

using Microsoft.Extensions.Options;

using MongoDB.Driver;

using ThreadService.Model;

public class CommentRepository : ICommentRepository
{
    private readonly IMongoCollection<Users> _usersCollection;
    private readonly IMongoCollection<Comments> _commentsCollection;
    private readonly ILogger<CommentRepository> _logger;

    public CommentRepository(IOptions<ForumApiDatabaseSettings> forumApiDatabaseSettings, ILogger<CommentRepository> logger)
    {
        _logger = logger;
        var mongoClient = new MongoClient(forumApiDatabaseSettings.Value.ConnectionString);
        var mongoDatabase = mongoClient.GetDatabase(forumApiDatabaseSettings.Value.DatabaseName);
        _usersCollection = mongoDatabase.GetCollection<Users>(forumApiDatabaseSettings.Value.UsersCollectionName);
        _commentsCollection = mongoDatabase.GetCollection<Comments>(forumApiDatabaseSettings.Value.CommentsCollectionName);
    }

    public async Task<Comments?> GetById(Guid id)
    {
        return await _commentsCollection.Find(x => x.Id == id).FirstOrDefaultAsync();
    }

    public async Task<Comments> Insert(Comments comment)
    {
        await _commentsCollection.InsertOneAsync(comment);
        return comment;
    }

    public async Task<List<Comments>> GetByThreadId(Guid threadId, Paginated paginated)
    {
        var skip = paginated.Page * paginated.Limit;
        var comments = await _commentsCollection
            .Find(x => x.ThreadId == threadId)
            .SortBy(x => x.Id)
            .Skip(skip)
            .Limit(paginated.Limit)
            .ToListAsync();
        return await populateComments(comments);
    }

    public async Task Delete(Guid id)
    {
        await _commentsCollection.DeleteOneAsync(x => x.Id == id);
    }

    private async Task<List<Comments>> populateComments(List<Comments> comments)
    {
        var userIds = comments.Select(x => x.AuthorId).Distinct();
        var filter = Builders<Users>.Filter.In(x => x.Id, userIds);
        var users = await _usersCollection.Find(filter).ToListAsync();
        return comments.Select(x =>
        {
            x.User = users.Find(user => user.Id == x.AuthorId);
            return x;
        }).ToList();
    }
}
