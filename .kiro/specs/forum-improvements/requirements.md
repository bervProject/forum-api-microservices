# Requirements Document

## Introduction

This spec covers three open GitHub issues of the forum API microservices repository:

- Issue 1, "Improvement (Additional)": publish Docker images to GitHub Packages, optionally publish to AWS ECR, add Search Threads, Popular Threads, Thread Comments, and a Deployment Guide.
- Issue 2, "Database Diagram": a simplified data diagram, without images (text-based, for example Mermaid).
- Issue 5, "Readme": update local test instructions for a complete integration.

Search Threads already exists in the Thread Service (`GET /threads/search`, backed by a MongoDB text index on title and post). This spec only requires that it stays working and is documented. The `Comments` and `ThreadUpvotes` models already exist in the Thread Service but have no endpoints or repository.

Assumptions: popular threads are ranked by upvote count; ECR publishing is optional and disabled unless configured; the database diagram covers the MongoDB collections and the Redis-backed entities.

## Glossary

- **Thread_Service**: The .NET service in `app/thread-service/ThreadService` that manages threads, comments, and upvotes.
- **Auth_Service**: The Node/TypeScript service in `app/auth-service` that verifies tokens through `/auth/verify`.
- **Thread**: A forum post stored in the Threads collection (title, post, category, tags, author).
- **Comment**: A reply to a Thread, optionally a reply to another Comment through `ReplyId`.
- **Upvote**: A record in the ThreadUpvotes collection linking one author to one Thread.
- **Popularity_Count**: The number of Upvotes recorded for a Thread.
- **Authenticated_Request**: A request whose bearer token Auth_Service verifies successfully.
- **Publish_Workflow**: A GitHub Actions workflow that builds and pushes Docker images of the three services.
- **GHCR**: GitHub Container Registry, shown as GitHub Packages.
- **ECR**: AWS Elastic Container Registry.
- **Root_README**: The `README.md` file at the repository root.
- **Deployment_Guide**: A Markdown document describing how to deploy the services.
- **Database_Diagram**: A text-based (Mermaid) entity relationship diagram in Markdown.

## Requirements

### Requirement 1: Publish images to GitHub Packages

**User Story:** As a maintainer, I want Docker images published to GitHub Packages, so that I can deploy prebuilt images.

#### Acceptance Criteria

1. WHEN a version tag is pushed to the repository, THE Publish_Workflow SHALL build the Docker image of each of Auth_Service, User Service, and Thread_Service.
2. WHEN a version tag is pushed to the repository, THE Publish_Workflow SHALL push each built image to GHCR under the repository owner namespace, tagged with the version tag.
3. THE Publish_Workflow SHALL authenticate to GHCR with the `GITHUB_TOKEN` secret and the `packages: write` permission.
4. IF an image build fails, THEN THE Publish_Workflow SHALL fail the run without pushing the image of that service.

### Requirement 2: Optional AWS ECR publishing

**User Story:** As a maintainer, I want optional publishing to AWS ECR, so that I can deploy on AWS without changing the GHCR flow.

#### Acceptance Criteria

1. WHERE ECR publishing is enabled through a repository variable, THE Publish_Workflow SHALL push each built image to ECR.
2. WHERE ECR publishing is not enabled, THE Publish_Workflow SHALL skip all ECR steps.
3. THE Publish_Workflow SHALL read ECR credentials and registry settings from repository secrets and variables, and SHALL NOT contain them in the repository.
4. IF the ECR push fails, THEN THE Publish_Workflow SHALL still complete the GHCR push of the same image.

### Requirement 3: Search threads

**User Story:** As a forum user, I want to search threads by keyword, so that I can find relevant discussions.

#### Acceptance Criteria

1. WHEN a client sends `GET /threads/search` with a `keyword` query parameter, THE Thread_Service SHALL return the Threads whose title or post matches the keyword, case-insensitively.
2. WHEN a matching Thread is returned, THE Thread_Service SHALL include the author information of that Thread.
3. IF the `keyword` query parameter is missing or empty, THEN THE Thread_Service SHALL respond with HTTP 400.
4. WHEN no Thread matches the keyword, THE Thread_Service SHALL return an empty list with HTTP 200.

### Requirement 4: Upvote threads

**User Story:** As a forum user, I want to upvote threads, so that popularity can be measured.

#### Acceptance Criteria

1. WHEN an Authenticated_Request sends `POST /threads/{id}/upvotes`, THE Thread_Service SHALL record one Upvote for the authenticated user on that Thread.
2. IF the authenticated user already has an Upvote on the Thread, THEN THE Thread_Service SHALL leave the Upvote count unchanged and respond with HTTP 200.
3. IF the request is not an Authenticated_Request, THEN THE Thread_Service SHALL respond with HTTP 401.
4. IF the Thread does not exist, THEN THE Thread_Service SHALL respond with HTTP 404.
5. WHEN an Authenticated_Request sends `DELETE /threads/{id}/upvotes`, THE Thread_Service SHALL remove the Upvote of the authenticated user on that Thread.

### Requirement 5: Popular threads

**User Story:** As a forum user, I want to see popular threads, so that I can read the most discussed topics.

#### Acceptance Criteria

1. WHEN a client sends `GET /threads/popular`, THE Thread_Service SHALL return Threads ordered by Popularity_Count in descending order.
2. WHEN two Threads have equal Popularity_Count, THE Thread_Service SHALL order them by Thread id in a stable, deterministic way.
3. WHEN the `limit` and `page` query parameters are supplied, THE Thread_Service SHALL return only the requested page of results.
4. WHEN a Thread is returned, THE Thread_Service SHALL include its Popularity_Count and its author information.
5. IF `limit` is less than 1 or `page` is less than 0, THEN THE Thread_Service SHALL respond with HTTP 400.

### Requirement 6: Thread comments

**User Story:** As a forum user, I want to comment on threads, so that I can take part in discussions.

#### Acceptance Criteria

1. WHEN an Authenticated_Request sends `POST /threads/{id}/comments` with a comment text, THE Thread_Service SHALL store a Comment with the authenticated user as author.
2. WHEN the request body contains a `ReplyId`, THE Thread_Service SHALL store the Comment as a reply to the Comment with that id.
3. IF the request is not an Authenticated_Request, THEN THE Thread_Service SHALL respond with HTTP 401.
4. IF the Thread does not exist, THEN THE Thread_Service SHALL respond with HTTP 404.
5. IF the comment text is missing or empty, THEN THE Thread_Service SHALL respond with HTTP 400.
6. IF `ReplyId` refers to a Comment that does not belong to the same Thread, THEN THE Thread_Service SHALL respond with HTTP 400.
7. WHEN a client sends `GET /threads/{id}/comments`, THE Thread_Service SHALL return the Comments of that Thread with author information, supporting `limit` and `page` query parameters.
8. WHEN an Authenticated_Request sends `DELETE /threads/{id}/comments/{commentId}` and the authenticated user is the Comment author, THE Thread_Service SHALL delete the Comment.
9. IF the authenticated user is not the Comment author, THEN THE Thread_Service SHALL respond with HTTP 403 and keep the Comment.
10. THE Thread_Service SHALL read the Comments collection name from `ForumApiDatabase__CommentsCollectionName`, and SHALL create an index on `ThreadId` in that collection at startup.

### Requirement 7: Database diagram

**User Story:** As a developer, I want a database diagram, so that I can understand the stored data quickly.

#### Acceptance Criteria

1. THE Database_Diagram SHALL show the Users, Threads, Comments, and ThreadUpvotes entities with their key fields and relationships.
2. THE Database_Diagram SHALL be written as Mermaid text and SHALL NOT use image files.
3. THE Root_README SHALL contain or link to the Database_Diagram.
4. THE Database_Diagram SHALL list the Redis-backed token data used by Auth_Service.

### Requirement 8: Local integration README

**User Story:** As a developer, I want complete local test instructions in the README, so that I can run an integration of all services.

#### Acceptance Criteria

1. THE Root_README SHALL describe the steps to start infrastructure only, and the steps to build and run all services with Docker Compose.
2. THE Root_README SHALL list the host port of each service and of each infrastructure tool.
3. THE Root_README SHALL describe an end-to-end flow covering register, login, token verification, thread creation, comment creation, upvote, popular threads, and search, with example requests.
4. THE Root_README SHALL state that the credentials shown are for local development only.
5. THE Root_README SHALL link to the Deployment_Guide.

### Requirement 9: Deployment guide

**User Story:** As an operator, I want a deployment guide, so that I can run the services outside my machine.

#### Acceptance Criteria

1. THE Deployment_Guide SHALL list the required environment variables of each service.
2. THE Deployment_Guide SHALL explain how to pull images from GHCR, and, where ECR is enabled, from ECR.
3. THE Deployment_Guide SHALL explain how to run the services with Docker Compose using the published images.
4. THE Deployment_Guide SHALL explain how the User Service and Thread_Service reach Auth_Service through `AuthServiceSettings__AuthServiceVerify`.
5. THE Deployment_Guide SHALL instruct operators to replace local-development secrets with their own values.
