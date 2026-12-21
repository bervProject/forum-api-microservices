# Design Document

## Overview

This design implements the work from GitHub issues 1, 2 and 5:

- Thread Service gains upvotes, popular threads, and comments. Search Threads already exists (`GET /threads/search`) and gets input validation only.
- A new GitHub Actions workflow publishes Docker images to GHCR, with opt-in ECR publishing.
- Documentation: a Mermaid database diagram, an expanded Root README with an end-to-end local flow, and a Deployment Guide.

Key decisions:

- Popularity is the count of documents in the `ThreadUpvotes` collection per thread. Ranking runs as a MongoDB aggregation (`$group` / `$lookup` / `$sort` / `$skip` / `$limit`) so it scales without loading all upvotes into memory.
- Upvote idempotence is enforced by a unique compound index on `(ThreadId, AuthorId)` plus an upsert, so concurrent duplicate requests cannot create two records.
- New code follows the existing layering: `Model`, `Repository`, `Services`, and minimal-API endpoints in `Program.cs`. Authentication reuses `IAuthService.Verify`, as `Insert` does today.
- The changes are scoped to Thread Service, CI workflows, and docs. The `/auth/verify` contract is unchanged.
- Docs live in `docs/` and the root README, in Mermaid text only (issue 2: no images).

## Architecture

```mermaid
flowchart LR
  Client --> TS[Thread Service]
  TS -->|POST /auth/verify| AS[Auth Service]
  TS --> Mongo[(MongoDB)]
  AS --> Mongo
  AS --> Redis[(Redis)]
  GH[GitHub Actions publish.yml] -->|push tag| GHCR[(GHCR)]
  GH -.->|if ECR_ENABLED| ECR[(AWS ECR)]
```

```mermaid
sequenceDiagram
  participant C as Client
  participant T as Thread Service
  participant A as Auth Service
  participant M as MongoDB
  C->>T: POST /threads/{id}/upvotes (Bearer)
  T->>A: verify token
  A-->>T: success, userId
  T->>M: thread exists?
  T->>M: upsert ThreadUpvotes (ThreadId, AuthorId)
  T-->>C: 200
```

## Components and Interfaces

### HTTP endpoints (Thread Service)

| Method | Path | Auth | Success | Errors |
|---|---|---|---|---|
| GET | `/threads/search?keyword=` | no | 200 list | 400 empty keyword |
| POST | `/threads/{id}/upvotes` | yes | 200 | 401, 404 |
| DELETE | `/threads/{id}/upvotes` | yes | 200 | 401, 404 |
| GET | `/threads/popular?limit=&page=` | no | 200 list of `PopularThread` | 400 invalid paging |
| POST | `/threads/{id}/comments` | yes | 200 Comment | 400, 401, 404 |
| GET | `/threads/{id}/comments?limit=&page=` | no | 200 list | 400 invalid paging, 404 |
| DELETE | `/threads/{id}/comments/{commentId}` | yes | 200 | 401, 403, 404 |

`/threads/popular` and `/threads/search` are literal routes and take precedence over `/threads/{id}` (Guid constraint is added to `{id}` routes where missing, to avoid ambiguity).

### Repository

`IThreadRepository` keeps its current methods. Two new interfaces follow the same pattern:

```csharp
public interface IUpvoteRepository
{
    Task Add(Guid threadId, Guid authorId);      // upsert, idempotent
    Task Remove(Guid threadId, Guid authorId);
    Task<List<PopularThread>> GetPopular(Paginated paginated);
}

public interface ICommentRepository
{
    Task<Comments?> GetById(Guid id);
    Task<Comments> Insert(Comments comment);
    Task<List<Comments>> GetByThreadId(Guid threadId, Paginated paginated);
    Task Delete(Guid id);
}
```

`IThreadRepository` gains `Task<bool> Exists(Guid id)`.

### Services

`IUpvoteServices` and `ICommentServices` return `IResult`, mirroring `ThreadServices.Insert`. Each verifies the bearer token with `IAuthService.Verify`, checks the thread exists, then calls the repository. A shared paging validator rejects `limit < 1` or `page < 0`. `ThreadServices.SearchThreads` rejects null, empty or whitespace keywords.

### Hosted service

`IndexCreationService` additionally creates:

- unique index on `ThreadUpvotes (ThreadId, AuthorId)`,
- index on `ThreadUpvotes.ThreadId`,
- index on `Comments.ThreadId`.

### CI/CD

New `.github/workflows/publish.yml`:

- Trigger: push of tags `v*`.
- Matrix: `auth-service`, `user-service`, `thread-service`.
- Permissions: `contents: read`, `packages: write`.
- Steps: checkout, `docker/login-action` to `ghcr.io` with `GITHUB_TOKEN`, `docker/metadata-action`, `docker/build-push-action` tagged `ghcr.io/<owner>/forum-api-<service>:<tag>`.
- ECR job: runs only when `vars.ECR_ENABLED == 'true'`, needs the GHCR job of the same service to have built the image, uses `aws-actions/configure-aws-credentials` and `aws-actions/amazon-ecr-login` with secrets `AWS_ACCESS_KEY_ID`, `AWS_SECRET_ACCESS_KEY` and variables `AWS_REGION`, `ECR_REGISTRY`. It is a separate job, so an ECR failure cannot undo the GHCR push.
- Build failure stops the matrix entry before push because build and push occur in one `build-push-action` step.

### Documentation

- `docs/database.md`: Mermaid `erDiagram` for Users, Threads, Comments, ThreadUpvotes, and Redis token keys.
- `docs/deployment.md`: environment variables per service, pulling from GHCR/ECR, a compose example using published images, auth verify wiring, secret replacement.
- `README.md`: ports table, infra-only and full-stack steps, end-to-end curl flow, links to the diagram and deployment guide.

## Data Models

```csharp
public class PopularThread
{
    public Threads Thread { get; set; }   // includes User
    public long Popularity { get; set; }  // Popularity_Count
}
```

`ThreadUpvotes` and `Comments` exist unchanged. `ForumApiDatabaseSettings` gains `ThreadUpvotesCollectionName`, and `appsettings.json` and the compose file set both it and `CommentsCollectionName` (`ForumApiDatabase__CommentsCollectionName`, `ForumApiDatabase__ThreadUpvotesCollectionName`).

Popular aggregation, in order: `$group` upvotes by `ThreadId` with `$sum: 1`, `$lookup` to Threads, `$unwind`, `$sort {count: -1, _id: 1}`, `$skip page*limit`, `$limit limit`, then author population through the existing `populateThreads` logic. Threads with zero upvotes are appended after the ranked ones by a second query ordered by `_id` when the page extends past the ranked set, so every thread is ranked in one total order `(count desc, id asc)`.

```mermaid
erDiagram
  USERS ||--o{ THREADS : writes
  USERS ||--o{ COMMENTS : writes
  USERS ||--o{ THREAD_UPVOTES : gives
  THREADS ||--o{ COMMENTS : has
  THREADS ||--o{ THREAD_UPVOTES : receives
  COMMENTS ||--o{ COMMENTS : "replies to"
```

## Error Handling

| Condition | Response |
|---|---|
| Missing/invalid bearer token | 401 |
| Thread or comment not found | 404 |
| Empty keyword, empty comment text, bad paging, reply to comment of another thread | 400 |
| Deleting someone else's comment | 403, comment kept |
| Unexpected exception | logged with `ILogger`, 400 for writes as `ThreadServices.Insert` does today |
| Duplicate upvote (including a unique-index race) | caught, treated as success, 200 |

## Testing Strategy

There is no test project today. Add `app/thread-service/ThreadService.Tests` (xUnit, FsCheck.Xunit for property tests, minimum 100 iterations per property), using in-memory fake repositories for service-level tests and a Testcontainers MongoDB for repository integration tests. The Thread CI workflow already runs `dotnet build`; extend it to run `dotnet test` (the solution file picks up the new project).

- Properties: Properties 1 to 6 below, over an in-memory reference implementation of the upvote and comment repository contracts, and the same properties re-run against the Mongo repositories as integration tests.
- Examples: 401/404/403 responses, `ReplyId` cross-thread rejection, search matching and author population, empty search result.
- Smoke: workflow YAML review (trigger, permissions, ECR condition, no secrets committed), index creation at startup, documentation contents checked by review.

## Correctness Properties

*A property is a characteristic that holds across all valid executions of the system.*

### Property 1: Upvote idempotence

*For any* thread, user, and number n ≥ 1 of identical upvote requests, the Popularity_Count of the thread after n requests equals the count after one request, and exactly one Upvote exists for that user and thread.

**Validates: Requirements 4.1, 4.2**

### Property 2: Upvote round trip

*For any* thread and user, upvoting and then removing the upvote returns the Popularity_Count to its original value.

**Validates: Requirements 4.5**

### Property 3: Popular ordering is a total order

*For any* set of threads and upvotes, the full popular list is sorted by Popularity_Count descending, then by thread id ascending, and contains every thread exactly once.

**Validates: Requirements 5.1, 5.2**

### Property 4: Popular pagination partitions the list

*For any* valid `limit` and the set of pages `0..n`, each page has at most `limit` items, and the concatenation of all pages equals the full popular list.

**Validates: Requirements 5.3**

### Property 5: Popular entries report correct counts

*For any* returned popular entry, its Popularity_Count equals the number of Upvotes stored for that thread.

**Validates: Requirements 5.4**

### Property 6: Invalid paging is rejected

*For any* `limit < 1` or `page < 0`, popular and comment listing respond with HTTP 400.

**Validates: Requirements 5.5, 6.7**

### Property 7: Comment author is the verified user

*For any* verified user id and valid comment text, the stored Comment has `AuthorId` equal to that user id, regardless of any `AuthorId` in the request body.

**Validates: Requirements 6.1**

### Property 8: Blank comments are rejected

*For any* comment text that is null, empty, or whitespace only, comment creation responds with HTTP 400 and stores nothing.

**Validates: Requirements 6.5**

### Property 9: Comment listing is scoped to the thread and partitioned by pages

*For any* set of comments across threads, listing a thread returns only comments with that `ThreadId`, and the pages of valid `limit` concatenate to all comments of that thread.

**Validates: Requirements 6.7**

### Property 10: Blank search keywords are rejected

*For any* keyword that is null, empty, or whitespace only, search responds with HTTP 400.

**Validates: Requirements 3.3**
