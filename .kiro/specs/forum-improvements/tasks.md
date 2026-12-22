# Implementation Plan: Forum Improvements

## Overview

Implement upvotes, popular threads, comments, and search validation in the Thread Service (C#), add the publish workflow, and write the docs. All paths are under the repository root.

## Tasks

- [x] 1. Configuration, models, and indexes in Thread Service
  - [x] 1.1 Add `ThreadUpvotesCollectionName` to `ForumApiDatabaseSettings`, set it and `CommentsCollectionName` in `appsettings.json` and the `thread-services` block of `docker-compose.yml`
    - _Requirements: 6.10_
  - [x] 1.2 Add the `PopularThread` model and a shared paging validator
    - _Requirements: 5.4, 5.5_
  - [x] 1.3 Extend `IndexCreationService` with the unique `(ThreadId, AuthorId)` index on upvotes, a `ThreadId` index on upvotes, and a `ThreadId` index on comments
    - _Requirements: 4.2, 6.10_

- [x] 2. Repositories
  - [x] 2.1 Add `Exists(Guid id)` to `IThreadRepository` and `ThreadRepository`
    - _Requirements: 4.4, 6.4_
  - [x] 2.2 Implement `IUpvoteRepository` and `UpvoteRepository` (idempotent upsert, remove, popular aggregation with `(count desc, id asc)` order and zero-upvote threads appended)
    - _Requirements: 4.1, 4.2, 4.5, 5.1, 5.2, 5.3, 5.4_
  - [x] 2.3 Implement `ICommentRepository` and `CommentRepository` (get by id, insert, list by thread with paging, delete)
    - _Requirements: 6.1, 6.2, 6.7, 6.8_

- [x] 3. Services
  - [x] 3.1 Implement `IUpvoteServices` and `UpvoteServices` with token verification, thread existence checks, and popular listing
    - _Requirements: 4.1, 4.2, 4.3, 4.4, 4.5, 5.1, 5.5_
  - [x] 3.2 Implement `ICommentServices` and `CommentServices` with token verification, text validation, same-thread `ReplyId` check, author-only delete, and listing
    - _Requirements: 6.1, 6.2, 6.3, 6.4, 6.5, 6.6, 6.7, 6.8, 6.9_
  - [x] 3.3 Reject blank keywords in `ThreadServices.SearchThreads` with HTTP 400 and keep empty results as HTTP 200
    - _Requirements: 3.1, 3.2, 3.3, 3.4_

- [x] 4. Endpoints and wiring in `Program.cs`
  - [x] 4.1 Register the new repositories and services, and map the upvote, popular, and comment routes with Guid-constrained `{id}` segments
    - _Requirements: 3.3, 4.1, 5.1, 6.1, 6.7, 6.8_

- [x] 5. Checkpoint
  - Run `dotnet build` in `app/thread-service` and ensure it succeeds. Ask the user if questions arise.

- [x] 6. Tests
  - [x] 6.1 Create `ThreadService.Tests` (xUnit, FsCheck.Xunit, Testcontainers.MongoDb), add it to `thread-service.sln`, and extend `.github/workflows/thread.yml` to run `dotnet test`
    - _Requirements: 4.1, 5.1, 6.1_
  - [x] 6.2 Write property test for upvote idempotence
    - **Property 1: Upvote idempotence**
    - **Validates: Requirements 4.1, 4.2**
  - [x] 6.3 Write property test for upvote round trip
    - **Property 2: Upvote round trip**
    - **Validates: Requirements 4.5**
  - [x] 6.4 Write property test for popular ordering
    - **Property 3: Popular ordering is a total order**
    - **Validates: Requirements 5.1, 5.2**
  - [x] 6.5 Write property test for popular pagination
    - **Property 4: Popular pagination partitions the list**
    - **Validates: Requirements 5.3**
  - [x] 6.6 Write property test for popular counts
    - **Property 5: Popular entries report correct counts**
    - **Validates: Requirements 5.4**
  - [x] 6.7 Write property test for invalid paging
    - **Property 6: Invalid paging is rejected**
    - **Validates: Requirements 5.5, 6.7**
  - [x] 6.8 Write property test for comment author
    - **Property 7: Comment author is the verified user**
    - **Validates: Requirements 6.1**
  - [x] 6.9 Write property test for blank comments
    - **Property 8: Blank comments are rejected**
    - **Validates: Requirements 6.5**
  - [x] 6.10 Write property test for comment listing
    - **Property 9: Comment listing is scoped to the thread and partitioned by pages**
    - **Validates: Requirements 6.7**
  - [x] 6.11 Write property test for blank search keywords
    - **Property 10: Blank search keywords are rejected**
    - **Validates: Requirements 3.3**
  - [x] 6.12 Write example tests for 401, 403, 404 responses, cross-thread `ReplyId`, and search matching with author data
    - _Requirements: 3.1, 3.2, 3.4, 4.3, 4.4, 6.3, 6.4, 6.6, 6.9_

- [x] 7. Publish workflow
  - [x] 7.1 Add `.github/workflows/publish.yml` that builds and pushes the three service images to GHCR on `v*` tags with `packages: write`
    - _Requirements: 1.1, 1.2, 1.3, 1.4_
  - [x] 7.2 Add a separate ECR job gated on `vars.ECR_ENABLED == 'true'`, using secrets and variables for credentials and registry
    - _Requirements: 2.1, 2.2, 2.3, 2.4_

- [x] 8. Documentation
  - [x] 8.1 Write `docs/database.md` with a Mermaid `erDiagram` and the Redis token keys used by Auth Service
    - _Requirements: 7.1, 7.2, 7.4_
  - [x] 8.2 Write `docs/deployment.md` covering environment variables, GHCR/ECR pulls, a compose example with published images, auth verify wiring, and secret replacement
    - _Requirements: 9.1, 9.2, 9.3, 9.4, 9.5_
  - [x] 8.3 Update `README.md` with a ports table, infra-only and full-stack steps, an end-to-end curl flow, a local-only credentials note, and links to the diagram and deployment guide
    - _Requirements: 7.3, 8.1, 8.2, 8.3, 8.4, 8.5_

- [x] 9. Final checkpoint
  - Run `dotnet build` and `dotnet test` in `app/thread-service` and `docker compose build` at the root. Ask the user if questions arise.

## Task Dependency Graph

```json
{
"waves": [
  { "id": 0, "tasks": ["1.1", "1.2", "7.1", "8.1"] },
  { "id": 1, "tasks": ["1.3", "2.1", "7.2", "8.2"] },
  { "id": 2, "tasks": ["2.2", "2.3"] },
  { "id": 3, "tasks": ["3.1", "3.2", "3.3"] },
  { "id": 4, "tasks": ["4.1"] },
  { "id": 5, "tasks": ["5"] },
  { "id": 6, "tasks": ["6.1", "8.3"] },
  { "id": 7, "tasks": ["6.2", "6.3", "6.4", "6.5", "6.6", "6.7", "6.8", "6.9", "6.10", "6.11", "6.12"] },
  { "id": 8, "tasks": ["9"] }
]
}
```
