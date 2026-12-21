# forum-api-microservices

Forum API Microservices

## Directory Structure

* [/app](/app/) : Microservices Source Code
    * Currently we have [Auth Service](/app/auth-service/), [User Service](/app/user-service/), and [Thread Service](/app/thread-service/).
* [docker-compose.yml](docker-compose.yml) : Containerize MongoDB & Redis. Will help for development.

## Ports

| Component | Host port | Container port | Notes |
|---|---|---|---|
| User Service | 9000 | 80 | `http://localhost:9000` |
| Auth Service | 9001 | 5000 | `http://localhost:9001` |
| Thread Service | 9002 | 80 | `http://localhost:9002` |
| Redis Stack | 6379 | 6379 | Redis server |
| Redis Stack UI | 8001 | 8001 | `http://localhost:8001` |
| MongoDB | 27017 | 27017 | user `root`, password `secretpass` |
| mongo-express | 8081 | 8081 | `http://localhost:8081` |
| Jaeger UI | 16686 | 16686 | `http://localhost:16686` |
| Jaeger OTLP | 4317, 4318 | 4317, 4318 | gRPC and HTTP |

> **Local development only.** The credentials in `docker-compose.yml` and `.env.example` (for example MongoDB `root` / `secretpass`) are for local use. Never reuse them in a shared or production environment. See the [Deployment Guide](docs/deployment.md) for replacing them.

## Run Locally

### Infrastructure only

Use this when you run one service from source and want the rest as containers.

1. Start Redis, MongoDB, Jaeger, and mongo-express: `docker compose up -d redis mongodb jaeger mongo-express`
2. Go to the service directory and follow its steps:
    * Auth Service (`app/auth-service`): copy `.env.example` to `.env`, fill in the connection strings, then `yarn install` and `yarn start:dev`.
    * User Service (`app/user-service`) and Thread Service (`app/thread-service`): `dotnet build`, then run the `UserService` or `ThreadService` project.

### Full stack

1. Build the images: `docker compose build`
2. Start everything: `docker compose up -d`
3. Check the containers with `docker compose ps`. Stop them with `docker compose down`.

User Service and Thread Service verify tokens through Auth Service (`AuthServiceSettings__AuthServiceVerify`, `http://auth-services:5000/auth/verify` in compose).

## End-to-End Flow

The commands below use `curl` against the full stack from the ports table. They use bash syntax and `jq` to read JSON. On Windows, run them in Git Bash or WSL.

```bash
# 1. Register a user. Id must be a Guid you generate.
USER_ID=$(uuidgen | tr 'A-Z' 'a-z')
curl -s -X POST http://localhost:9000/users \
  -H "Content-Type: application/json" \
  -d "{\"id\":\"$USER_ID\",\"name\":\"Alice\",\"email\":\"alice@example.com\",\"password\":\"P@ssw0rd-local\"}"

# 2. Log in. The response contains accessToken and refreshToken.
TOKEN=$(curl -s -X POST http://localhost:9001/auth/login \
  -H "Content-Type: application/json" \
  -d '{"email":"alice@example.com","password":"P@ssw0rd-local"}' | jq -r .accessToken)

# 3. Verify the access token. Returns {"message":"OK","id":"..."}.
curl -s -X POST http://localhost:9001/auth/verify \
  -H "Content-Type: application/json" \
  -d "{\"token\":\"$TOKEN\"}"

# 4. Create a thread (Bearer token required).
THREAD_ID=$(curl -s -X POST http://localhost:9002/threads \
  -H "Authorization: Bearer $TOKEN" -H "Content-Type: application/json" \
  -d '{"title":"Hello forum","post":"First post about microservices","category":"general","tags":["intro"]}' | jq -r .id)

# 5. Comment on the thread. Add "replyId" to reply to another comment of the same thread.
curl -s -X POST http://localhost:9002/threads/$THREAD_ID/comments \
  -H "Authorization: Bearer $TOKEN" -H "Content-Type: application/json" \
  -d '{"comment":"Nice to meet you"}'

# 6. List comments (limit >= 1, page >= 0).
curl -s "http://localhost:9002/threads/$THREAD_ID/comments?limit=10&page=0"

# 7. Upvote the thread. Repeating the call keeps one upvote. Use DELETE on the same URL to remove it.
curl -s -X POST http://localhost:9002/threads/$THREAD_ID/upvotes \
  -H "Authorization: Bearer $TOKEN"

# 8. Popular threads, ordered by upvote count.
curl -s "http://localhost:9002/threads/popular?limit=10&page=0"

# 9. Search threads by keyword in title or post.
curl -s "http://localhost:9002/threads/search?keyword=microservices"
```

If the create-thread response does not return an `id`, read it from `curl -s "http://localhost:9002/threads?limit=10&page=0"`.

Other routes:

* Auth Service: `POST /auth/refresh`, `POST /auth/logout` (body `{"token": "<refreshToken>"}`).
* User Service: `GET /users`, `GET /users/{id}`, `GET /userByEmail/{email}`, `PUT /users`, `PUT /users/password`, `DELETE /users`.
* Thread Service: `GET /threads?limit=&page=`, `GET /threads/{id}`, `GET /threads/user/{id}`, `PUT /threads/{id}`, `DELETE /threads/{id}`, `DELETE /threads/{id}/comments/{commentId}`.

## Documentation

* [Database diagram](docs/database.md): Mermaid ER diagram of MongoDB collections and Redis token keys.
* [Deployment guide](docs/deployment.md): environment variables, GHCR/ECR images, and Compose with published images.
## Software Architecture

![Software Architecture](docs/imgs/arch.jpeg)

## Vagrant Sample

### Provider - Virtual Box

```mermaid
architecture-beta
    group vm(server)[Virtual Machine]

    group docker(cloud)[Docker] in vm

    service sv1(server)[Service 1] in docker
    service sv2(server)[Service 2] in docker
    service db1(database)[Database 1] in docker
    service db2(database)[Database 2] in docker
    service redis(database)[Cache] in docker

    sv1:B -- T:db1
    sv2:B -- T:db2
    sv1:R -- L:redis
    sv2:L -- R:redis
```

### Docker without Vagrant

```mermaid
architecture-beta

    group docker(cloud)[Docker]

    service sv1(server)[Service 1] in docker
    service sv2(server)[Service 2] in docker
    service db1(database)[Database 1] in docker
    service db2(database)[Database 2] in docker
    service redis(database)[Cache] in docker

    sv1:B -- T:db1
    sv2:B -- T:db2
    sv1:R -- L:redis
    sv2:L -- R:redis
```


## License

MIT

```
MIT License

Copyright (c) 2022 Bervianto Leo Pratama's Personal Projects

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.

```