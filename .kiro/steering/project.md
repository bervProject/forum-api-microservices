# Forum API Microservices

Forum backend split into three services under `app/`. Shared infrastructure runs from the root `docker-compose.yml`.

## Services

| Service | Path | Stack | Compose port |
|---|---|---|---|
| Auth | `app/auth-service` | Node/TypeScript, Express, MongoDB, redis-om, argon2, jsonwebtoken, OpenTelemetry (OTLP) | 9001 (container 5000) |
| User | `app/user-service/UserService` | .NET 10, MongoDB.Driver, Redis.OM, AutoMapper, Argon2, Swashbuckle | 9000 (container 80) |
| Thread | `app/thread-service/ThreadService` | .NET 10, MongoDB.Driver, Redis.OM, Swashbuckle | 9002 (container 80) |

User and Thread call Auth at `/auth/verify` (setting `AuthServiceSettings__AuthServiceVerify`) to validate tokens.

Infrastructure in compose: Redis Stack (6379, UI 8001), MongoDB (27017, root/secretpass), Jaeger (UI 16686, OTLP 4317/4318), mongo-express (8081). All services share the `custom_backend` network.

## Commands

- Start infra only: `docker compose up -d redis mongodb jaeger mongo-express`
- Build and run everything: `docker compose build` then `docker compose up -d`
- Auth service (in `app/auth-service`, uses yarn): `yarn install`, `yarn start:dev`, `yarn compile` (tsc to `lib/`), `yarn lint`, `yarn fix`. Copy `.env.example` and fill in connection strings.
- .NET services (in `app/user-service` or `app/thread-service`): `dotnet build`

There are no automated tests. CI (`.github/workflows/{auth,user,thread}.yml`) builds each service on PRs touching its folder. Auth CI should pass `yarn compile` and `yarn lint`.

## Conventions

- Auth source layout: `src/{routes,services,repositories,entities}`, with logging in `logger.ts` and tracing in `instrumentation.ts`.
- .NET layout: `Model`, `Repository`, `Service`, and a hosted-service folder (`HostedServices` in User, `HosterService` in Thread). Formatting follows each service's `.editorconfig`.
- Configuration comes from environment variables. .NET uses the double-underscore form (`ForumApiDatabase__ConnectionString`). Never commit real secrets. The values in compose and `.env.example` are local-dev only.
- Dependabot manages dependency bumps. Keep changes scoped to one service unless a contract such as the `/auth/verify` endpoint changes.
