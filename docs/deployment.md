# Deployment Guide

This guide explains how to run the three services (Auth, User, Thread) outside a development machine, using the images published by the `publish.yml` workflow.

> **Warning:** The credentials in `docker-compose.yml`, `app/auth-service/.env.example` and the `appsettings*.json` files (for example `root` / `secretpass`, `superstrongsecrat123343333`, `refresh_secret123`) are for local development only. Replace every one of them before you deploy. See [Replacing local-development secrets](#replacing-local-development-secrets).

## Images

A push of a version tag (`v*`) builds and publishes one image per service:

| Service | Image |
|---|---|
| Auth | `ghcr.io/<owner>/forum-api-auth-service:<tag>` |
| User | `ghcr.io/<owner>/forum-api-user-service:<tag>` |
| Thread | `ghcr.io/<owner>/forum-api-thread-service:<tag>` |

`<owner>` is the lowercase GitHub user or organization that owns the repository, and `<tag>` is the pushed version tag (for example `v1.0.0`).

## Required environment variables

All configuration comes from environment variables. The .NET services use the double-underscore form for nested settings (`ForumApiDatabase__ConnectionString` maps to `ForumApiDatabase:ConnectionString`).

### Auth Service (`forum-api-auth-service`)

| Variable | Purpose | Example / default |
|---|---|---|
| `REDIS_CONNECTION_STRING` | Redis used for token data | `redis://redis:6379` |
| `MONGO_CONNECTION_STRING` | MongoDB connection string | `mongodb://<user>:<password>@mongodb:27017` |
| `MONGO_DB_NAME` | Database name | `ForumApi` |
| `MONGO_USER_COLLECTION` | Users collection name | `Users` |
| `AUTH_SECRET` | Secret that signs access tokens. **Set your own.** | none |
| `REFRESH_SECRET` | Secret that signs refresh tokens. **Set your own.** | none |
| `PORT` | Port the service listens on | `5000` |
| `JAEGER_URI` | OTLP HTTP endpoint for traces | `http://jaeger:4318` |
| `NODE_ENV` | Runtime mode | `production` |

### User Service (`forum-api-user-service`)

The container listens on port 80.

| Variable | Purpose | Example |
|---|---|---|
| `ForumApiDatabase__ConnectionString` | MongoDB connection string | `mongodb://<user>:<password>@mongodb:27017` |
| `ForumApiDatabase__DatabaseName` | Database name (`ForumApi` in `appsettings.json`) | `ForumApi` |
| `ForumApiDatabase__UsersCollectionName` | Users collection (`Users` in `appsettings.json`) | `Users` |
| `RedisConnectionString` | Redis connection string | `redis://redis:6379` |
| `AuthServiceSettings__AuthServiceVerify` | Full URL of Auth `/auth/verify` | `http://auth-service:5000/auth/verify` |
| `OTEL_EXPORTER_JAEGER_ENDPOINT` | Optional. Jaeger trace endpoint | `http://jaeger:14268/api/traces` |
| `OTEL_EXPORTER_JAEGER_AGENT_HOST` | Optional. Jaeger agent host | `jaeger` |

### Thread Service (`forum-api-thread-service`)

The container listens on port 80.

| Variable | Purpose | Example |
|---|---|---|
| `ForumApiDatabase__ConnectionString` | MongoDB connection string | `mongodb://<user>:<password>@mongodb:27017` |
| `ForumApiDatabase__DatabaseName` | Database name (`ForumApi` in `appsettings.json`) | `ForumApi` |
| `ForumApiDatabase__UsersCollectionName` | Users collection (`Users` in `appsettings.json`) | `Users` |
| `ForumApiDatabase__ThreadsCollectionName` | Threads collection (`Threads` in `appsettings.json`) | `Threads` |
| `ForumApiDatabase__CommentsCollectionName` | Comments collection | `Comments` |
| `ForumApiDatabase__ThreadUpvotesCollectionName` | Upvotes collection | `ThreadUpvotes` |
| `RedisConnectionString` | Redis connection string (set in the repository compose file) | `redis://redis:6379` |
| `AuthServiceSettings__AuthServiceVerify` | Full URL of Auth `/auth/verify` | `http://auth-service:5000/auth/verify` |
| `OTEL_EXPORTER_JAEGER_ENDPOINT` | Optional. Jaeger trace endpoint | `http://jaeger:14268/api/traces` |
| `OTEL_EXPORTER_JAEGER_AGENT_HOST` | Optional. Jaeger agent host | `jaeger` |

## Pulling images

### GitHub Container Registry (GHCR)

Public packages can be pulled without logging in. For private packages, log in with a personal access token that has the `read:packages` scope:

```bash
echo "$GHCR_TOKEN" | docker login ghcr.io -u <github-username> --password-stdin

docker pull ghcr.io/<owner>/forum-api-auth-service:<tag>
docker pull ghcr.io/<owner>/forum-api-user-service:<tag>
docker pull ghcr.io/<owner>/forum-api-thread-service:<tag>
```

A package created by the workflow is private by default. Change its visibility in the package settings on GitHub if you want anonymous pulls.

### AWS ECR (optional)

The workflow pushes to ECR only when the repository variable `ECR_ENABLED` is `true`. It reads the secrets `AWS_ACCESS_KEY_ID` and `AWS_SECRET_ACCESS_KEY` and the variables `AWS_REGION` and `ECR_REGISTRY` from the repository settings. The ECR repositories must exist before the first push. If the ECR push fails, the GHCR image is still published.

To pull from ECR, authenticate Docker with the AWS CLI:

```bash
aws ecr get-login-password --region <region> \
  | docker login --username AWS --password-stdin <ecr-registry>

docker pull <ecr-registry>/forum-api-auth-service:<tag>
```

Replace `<ecr-registry>` with the value of `ECR_REGISTRY` (for example `123456789012.dkr.ecr.eu-west-1.amazonaws.com`). The image names in ECR follow the repository names you created. Use the same names as the GHCR images unless you chose different ones.

## Running with Docker Compose

Save the following as `docker-compose.prod.yml` next to a `.env` file that holds your secrets (see the next section). To use ECR images, replace the `ghcr.io/<owner>` prefix with your ECR registry.

```yaml
services:
  redis:
    image: redis/redis-stack-server:7.4.0-v7
    restart: always
    volumes:
      - redis-data:/data
    networks:
      - backend

  mongodb:
    image: mongo:9
    restart: always
    environment:
      MONGO_INITDB_ROOT_USERNAME: ${MONGO_ROOT_USER}
      MONGO_INITDB_ROOT_PASSWORD: ${MONGO_ROOT_PASSWORD}
    volumes:
      - mongo-data:/data/db
    networks:
      - backend

  jaeger:
    image: jaegertracing/all-in-one:1.76.0
    environment:
      COLLECTOR_OTLP_ENABLED: "true"
    ports:
      - 16686:16686
    networks:
      - backend

  auth-service:
    image: ghcr.io/<owner>/forum-api-auth-service:${IMAGE_TAG}
    restart: always
    depends_on: [mongodb, redis, jaeger]
    environment:
      NODE_ENV: production
      PORT: 5000
      REDIS_CONNECTION_STRING: redis://redis:6379
      MONGO_CONNECTION_STRING: mongodb://${MONGO_ROOT_USER}:${MONGO_ROOT_PASSWORD}@mongodb:27017
      MONGO_DB_NAME: ForumApi
      MONGO_USER_COLLECTION: Users
      AUTH_SECRET: ${AUTH_SECRET}
      REFRESH_SECRET: ${REFRESH_SECRET}
      JAEGER_URI: http://jaeger:4318
    ports:
      - 9001:5000
    networks:
      - backend

  user-service:
    image: ghcr.io/<owner>/forum-api-user-service:${IMAGE_TAG}
    restart: always
    depends_on: [mongodb, redis, auth-service]
    environment:
      ForumApiDatabase__ConnectionString: mongodb://${MONGO_ROOT_USER}:${MONGO_ROOT_PASSWORD}@mongodb:27017
      RedisConnectionString: redis://redis:6379
      AuthServiceSettings__AuthServiceVerify: http://auth-service:5000/auth/verify
    ports:
      - 9000:80
    networks:
      - backend

  thread-service:
    image: ghcr.io/<owner>/forum-api-thread-service:${IMAGE_TAG}
    restart: always
    depends_on: [mongodb, redis, auth-service]
    environment:
      ForumApiDatabase__ConnectionString: mongodb://${MONGO_ROOT_USER}:${MONGO_ROOT_PASSWORD}@mongodb:27017
      ForumApiDatabase__CommentsCollectionName: Comments
      ForumApiDatabase__ThreadUpvotesCollectionName: ThreadUpvotes
      RedisConnectionString: redis://redis:6379
      AuthServiceSettings__AuthServiceVerify: http://auth-service:5000/auth/verify
    ports:
      - 9002:80
    networks:
      - backend

volumes:
  redis-data:
  mongo-data:

networks:
  backend:
    name: custom_backend
```

Start the stack:

```bash
docker compose -f docker-compose.prod.yml --env-file .env pull
docker compose -f docker-compose.prod.yml --env-file .env up -d
```

The example publishes only the three service ports and the Jaeger UI. It does not publish MongoDB, Redis or mongo-express. Keep it that way, or restrict access with a firewall, if the host is reachable from the internet.

## How User and Thread reach Auth

User Service and Thread Service do not validate tokens themselves. For each authenticated request they send the bearer token to Auth Service at the URL in `AuthServiceSettings__AuthServiceVerify`, and they accept the request only if Auth Service answers with success.

- The value must be the full URL including the path `/auth/verify`.
- Use the address the calling container can reach. In a shared compose network, use the Auth service name and its **container** port: `http://auth-service:5000/auth/verify`. Do not use the published host port (`9001`) from inside the network.
- If Auth Service runs on a different host, use its reachable address, for example `https://auth.example.com/auth/verify`.
- Both services need the same value pointing to the same Auth Service. The `appsettings.json` default (`http://localhost:9000/auth/verify`) is not valid in a container, so always override it.
- Start Auth Service first (`depends_on`) and make sure it uses the same MongoDB and Redis as the other services.

## Replacing local-development secrets

Replace these values with your own before any shared or production deployment:

| Local-dev value | Where it appears | What to do |
|---|---|---|
| MongoDB `root` / `secretpass` | `docker-compose.yml`, `ForumApiDatabase__ConnectionString`, `MONGO_CONNECTION_STRING`, `appsettings.json` | Create a strong root password and use a dedicated database user if possible. |
| `AUTH_SECRET`, `REFRESH_SECRET` | `app/auth-service/.env.example` | Generate long random values, for example `openssl rand -base64 48`. Use different values for each. |
| mongo-express credentials | `docker-compose.yml` | Do not deploy mongo-express, or protect it behind authentication and a private network. |

Guidelines:

- Keep real values in a `.env` file that is not committed, or in your platform's secret store (Docker secrets, Kubernetes secrets, a cloud secret manager). Never commit them.
- Changing `AUTH_SECRET` or `REFRESH_SECRET` invalidates tokens issued earlier.
- If you change the MongoDB root password after the volume was first created, the new value is not applied to the existing data. Set it before the first start or change it inside MongoDB.
- Use TLS in front of the services (a reverse proxy or load balancer) when they are reachable over a network you do not control.
