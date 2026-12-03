# Nexora .NET Microservices Platform

A containerized e-commerce platform built with **.NET 10**, **Angular 21**, and independently deployable backend services. This repository includes the Angular frontend, API gateway, business microservices, shared infrastructure, Docker Compose configuration, and application smoke tests.

> The checked-in Compose configuration is intended for local development. Review secrets, environment settings, network exposure, storage, TLS, scaling, observability, and operational controls before deploying to production.

## Architecture

```
┌─────────────────────────────────────────────────────────────────┐
│                          CLIENT (Browser)                       │
│                    Angular 18 + SSR + NgRx                      │
└────────────────────────────┬────────────────────────────────────┘
                             │ HTTP
                             ▼
┌─────────────────────────────────────────────────────────────────┐
│                        API GATEWAY (Ocelot)                     │
│         Routing, JWT Validation, Rate Limiting                  │
└─────┬──────────┬──────────┬──────────┬──────────┬──────────────┘
      │          │          │          │          │
      ▼          ▼          ▼          ▼          ▼
 ┌─────────┐ ┌────────┐ ┌────────┐ ┌────────┐ ┌──────────┐
 │  Auth   │ │Product │ │ Order  │ │Payment │ │Customer  │
 │Service  │ │Service │ │Service │ │Service │ │ Service  │
 └────┬────┘ └───┬────┘ └───┬────┘ └───┬────┘ └────┬─────┘
      │          │          │          │            │
      └──────────┴──────────┴──────────┴────────────┘
                             │
                    ┌────────┴────────┐
                    │  RabbitMQ       │  ← MassTransit (Event Bus)
                    │  (MassTransit)  │
                    └────────┬────────┘
                             │ Events
                    ┌────────┴──────────────┐
                    │                       │
             ┌──────┴──────┐     ┌──────────┴──────┐
             │Notification │     │  Report          │
             │  Service    │     │  Service         │
             └─────────────┘     └─────────────────┘

         ┌──────────────┐   ┌───────┐   ┌───────┐   ┌───────┐
         │  PostgreSQL  │   │ Redis │   │ S3 API│   │Aggreg.│
         │  (per svc)   │   │Cache  │   │ (S3)  │   │Service│
         └──────────────┘   └───────┘   └───────┘   └───────┘
```

## Services

| Component | Responsibility |
|---|---|
| ApiGateway | Ocelot routing and JWT-protected API entry point |
| AuthService | Registration, login, JWT access tokens, refresh sessions, roles, and permissions |
| ProductService | Product catalog, categories, product media, and product-related events |
| CustomerService | Customer profiles, customer media, and customer-related operations |
| OrderService | Order creation, retrieval, lifecycle, and order events |
| PaymentService | Payment records, payment status, and supported payment operations |
| ReportService | Dashboard, revenue, and stock snapshot reporting |
| NotificationService | Email notifications consumed from RabbitMQ |
| AggregatorService | Aggregated profile and dashboard data |
| CommonService | Shared data access, API response, validation, caching, media, and security components |

## Technology stack

| Area | Technology |
|---|---|
| Backend | .NET 10 / ASP.NET Core |
| Data access | Entity Framework Core 10 |
| API gateway | Ocelot |
| Database | PostgreSQL |
| Messaging | RabbitMQ + MassTransit |
| Cache | Redis |
| Object storage | MinIO (S3-compatible) |
| Authentication | JWT Bearer, BCrypt |
| Email | MailKit / MimeKit; Mailpit for local development |
| Frontend | Angular 21.2.x, TypeScript |
| Frontend state | NgRx 21.1.x |
| UI | NG-ZORRO 21.3.x |
| Rendering | Angular SSR |
| Containers | Docker and Docker Compose |

## Repository layout

```text
.
├── ApiGateway/
├── AggregatorService/
├── AuthService/
├── CommonService/
├── CustomerService/
├── NotificationService/
├── OrderService/
├── PaymentService/
├── ProductService/
├── ReportService/
├── nexora-frontend/
│   ├── src/
│   ├── Dockerfile
│   ├── package.json
│   └── server.ts
├── Nexora_Smoke_tests.md
├── Nexora_Smoke_tests.ps1
├── docker-compose.yml
├── .env.example
└── README.md
```

## Prerequisites

- Docker Desktop with Docker Compose v2
- .NET 10 SDK (for local backend builds)
- Node.js 20.19+ and npm (for local frontend development; the frontend image uses Node 24)
- PowerShell 7 recommended for the smoke-test script

## Configure local environment

1. Copy the example environment file:

   **PowerShell**
   ```powershell
   Copy-Item .env.example .env
   ```

   **Bash**
   ```bash
   cp .env.example .env
   ```

2. Edit .env and replace every change_me placeholder with strong, unique local values. Configure the PostgreSQL/service database passwords, RabbitMQ credentials, Redis password, MinIO password, JWT secrets, and initial administrator password.
3. Keep .env private. It is ignored by Git; never commit real credentials.
4. The initial administrator settings are NEXORA_ADMIN_EMAIL and NEXORA_ADMIN_PASSWORD. The AuthService bootstrapper creates the initial ADMIN account when one does not already exist. Protect the configured password and change it from the example value.
5. The Compose services currently use ASPNETCORE_ENVIRONMENT=Development. Product category and demo-product bootstrap data is gated to Development. Do not carry the development environment setting into a production deployment.

.env.example documents the supported variable names and safe placeholders. The local SMTP configuration uses Mailpit at mailpit:1025; its web inbox is available at the endpoint below.

## Run the complete stack

Run these commands from the repository root:

```powershell
docker compose config -q
docker compose up -d --build
docker compose ps
```

The first build can take several minutes because Docker builds the backend services and the Angular SSR frontend.

### Local endpoints

| Component | Endpoint |
|---|---|
| Angular frontend | http://localhost:4200 |
| API Gateway | http://localhost:5000 |
| PostgreSQL | localhost:5555 |
| RabbitMQ AMQP | localhost:5600 |
| RabbitMQ Management UI | http://localhost:15673 |
| Redis | localhost:6379 |
| MinIO API | http://localhost:9000 |
| MinIO Console | http://localhost:9001 |
| Mailpit inbox | http://localhost:8025 |

Credentials for PostgreSQL, RabbitMQ, Redis, and MinIO are configured through .env. Mailpit is intended for local email testing.

### Useful Docker commands

```powershell
# Check service state
docker compose ps

# Follow all service logs
docker compose logs -f

# Follow selected application logs
docker compose logs -f apigateway authservice productservice

# Restart the stack
docker compose restart

# Stop containers without deleting persistent volumes
docker compose down
```

Do not add -v to docker compose down unless you intentionally want to delete the persistent database, Redis, and MinIO volumes.

## Build and run locally

### Backend

From the repository root:

```powershell
dotnet restore
dotnet build
```

To run a service directly, use a separate terminal for each service and ensure its dependencies and connection strings are configured for host access. For example:

```powershell
dotnet run --project ApiGateway
dotnet run --project AuthService
dotnet run --project ProductService
```

The Compose network uses container DNS names such as postgres, rabbitmq, redis, and minio; those names are not automatically resolvable from a process running directly on the host. Use the corresponding published localhost ports and host-compatible settings for local processes.

### Angular frontend

```powershell
Set-Location .\nexora-frontend
npm ci
npm start
```

The Angular development server normally listens on http://localhost:4200. The frontend API base URL is configured in src/environments/environment.ts and src/environments/environment.prod.ts.

Build the production/SSR bundles:

```powershell
npm run build
```

The Docker Compose frontend is served by the included Node/Express SSR server on container port 4000, published locally as port 4200.

Before deploying the frontend outside the local Compose setup, configure its production API URL for the target environment. The checked-in local configuration points to the local API Gateway; a production browser must not depend on localhost:5000.

## Authentication and API

The local API base URL is:

```text
http://localhost:5000/api/v1
```

Known authentication routes include:

- POST /api/v1/auth/login
- GET /api/v1/auth/account

The login response exposes the access token in the API response envelope. Authenticated API calls use the Authorization: Bearer access-token header. Refresh-session handling uses the configured refresh-token cookie. Use the current API contracts for registration, OTP verification, refresh, logout, password reset, and email update.

JWT issuer and audience defaults are documented in .env.example as Nexora.Identity and Nexora.Api; use unique signing secrets outside local development.

## Application smoke tests

The repository includes:

- Nexora_Smoke_tests.ps1 — PowerShell checks for Compose container state, frontend and gateway reachability, unauthenticated API protection, and optional ADMIN/USER authenticated API access.
- Nexora_Smoke_tests.md — manual verification checklist for builds, authentication, frontend navigation, service behavior, messaging, infrastructure, and security.

Run from the repository root:

```powershell
# Run Docker, frontend, gateway, and unauthenticated API checks;
# prompts for the configured ADMIN password for authenticated checks.
.\Nexora_Smoke_tests.ps1

# Include USER-versus-ADMIN authorization checks.
.\Nexora_Smoke_tests.ps1 -UserEmail "user@example.com"

# Skip credential prompts and run non-authenticated checks only.
.\Nexora_Smoke_tests.ps1 -SkipLogin

# Skip individual dependency checks when needed.
.\Nexora_Smoke_tests.ps1 -SkipDocker -SkipFrontend
```

The script does not create, update, or delete business records. If login checks are enabled, it sends a login POST; this can create or refresh authentication-session state. Passwords and access tokens are not written to the report. Generated reports are written under test-results/, which is ignored by Git.

Review Nexora_Smoke_tests.md before treating a smoke-test run as a release sign-off. A successful script run does not replace browser-based USER/ADMIN checks or end-to-end business workflow testing.

## Development notes

- Product categories and demo products are seeded only when the application runs in the Development environment.
- The initial ADMIN bootstrap uses the configured environment credentials only when an ADMIN account needs to be created.
- MinIO stores product/customer media. Public media URLs must use the endpoint reachable by the intended client.
- Docker Compose named volumes preserve PostgreSQL, Redis, and MinIO data when containers are stopped or recreated.

## Production-readiness considerations

The included Compose setup is a local development baseline, not a production deployment specification. Before production use:

- Replace all sample secrets and rotate any credentials used during development.
- Set ASPNETCORE_ENVIRONMENT=Production and review bootstrap behavior.
- Configure the Angular production API URL for the deployed gateway.
- Terminate TLS and restrict service/database/object-storage ports.
- Use managed or properly backed-up persistent storage.
- Configure health monitoring, centralized logs, metrics, tracing, alerting, and resource limits.
- Review authorization, CORS, cookie settings, rate limiting, image upload validation, and secret management.
- Run dependency, container-image, and application security scans.

## License

This project is intended for educational and portfolio purposes.
