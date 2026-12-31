# Nexora .NET Microservices Platform

A containerized e-commerce platform built with **.NET 10**, **Angular 22 (SSR)** and independently deployable backend services, taken from "runs on my machine" to a **production-style, observable stack**: hardened containers, a single-entry reverse proxy, health-driven startup, and metrics, logs and distributed traces with Prometheus, Loki, Tempo and Grafana.

This repository contains the Angular frontend, the API gateway, nine .NET services, the infrastructure definitions (Docker Compose, nginx, Prometheus, Loki, Alloy, Grafana), helper scripts and application smoke tests.

> **Status:** the local/Docker platform and observability stack (metrics, logs and traces) are implemented. Azure DevOps YAML CI and IIS-targeted CD are now implemented; the CI pipeline and IIS CD deployment have both succeeded. Kubernetes, GitOps, Terraform and AWS deployment remain on the [roadmap](#roadmap). See [Production-readiness status](#production-readiness-status) for completed work and remaining items.

---

## Contents

- [What this project demonstrates](#what-this-project-demonstrates)
- [Architecture](#architecture)
- [Services](#services)
- [Technology stack](#technology-stack)
- [Repository layout](#repository-layout)
- [Quick start (Docker Compose)](#quick-start-docker-compose)
- [Endpoints and ports](#endpoints-and-ports)
- [Observability](#observability)
- [Health checks](#health-checks)
- [Container and edge design](#container-and-edge-design)
- [Configuration reference](#configuration-reference)
- [Run the services on the host (no app containers)](#run-the-services-on-the-host-no-app-containers)
- [IIS hosting and Azure DevOps YAML deployment](#iis-hosting-and-azure-devops-yaml-deployment)
- [Authentication and API](#authentication-and-api)
- [Testing](#testing)
- [Production-readiness status](#production-readiness-status)
- [Roadmap](#roadmap)
- [Troubleshooting](#troubleshooting)
- [Contributing and conventions](#contributing-and-conventions)
- [License](#license)

---

## What this project demonstrates

The original application worked locally. This repository documents the engineering work to make it operable:

| Area | Before | Now |
|---|---|---|
| Browser to API | Frontend hard-coded `http://localhost:5000` (broken on any real domain); `environment.prod.ts` was never applied | One public origin: an nginx **edge proxy** routes `/api/*` to the gateway and everything else to the frontend; the production build uses a relative `/api/v1` |
| Containers | Nine near-identical Dockerfiles, dev mode, root frontend | **One shared multi-stage Dockerfile**, Production by default, non-root, read-only filesystem, all Linux capabilities dropped, CPU/memory limits |
| Startup | Port-open checks only | **Readiness-driven** ordering: migrations run to completion, services wait for healthy dependencies |
| Database changes | Three services migrated on every startup | Schema changes only by **one-shot migration jobs** (EF migration bundles); auto-migrate is opt-in |
| Health | None | `/health/live` and `/health/ready` on every service; Redis/RabbitMQ degrade, PostgreSQL fails readiness |
| Metrics | None | OpenTelemetry in every service, scraped by **Prometheus** |
| Logs | Per-container free text | **JSON** logs shipped by **Alloy** to **Loki**, searchable in **Grafana** |
| Traces | None | **OpenTelemetry** spans (HTTP, SQL, RabbitMQ) sent to **Tempo**; one click between a trace and its logs |
| Local setup | Drift between host and Docker configuration | Single `.env` drives both Docker and host runs via scripts |
| Repo hygiene | Mixed line endings, committed dev password | `.gitattributes` (LF), secrets only in `.env`/user-secrets, gitleaks pre-commit |

---

## Architecture

```mermaid
flowchart LR
    user([Browser]) --> edge

    subgraph public[Single public entry point]
        edge["Edge proxy<br/>nginx, port 8088"]
    end

    edge -->|"/ (pages)"| fe["Frontend<br/>Angular SSR"]
    edge -->|"/api/*"| gw["API Gateway<br/>Ocelot"]
    fe -.->|server-side calls| gw

    gw --> auth[AuthService]
    gw --> product[ProductService]
    gw --> order[OrderService]
    gw --> payment[PaymentService]
    gw --> customer[CustomerService]
    gw --> report[ReportService]
    gw --> agg[AggregatorService]

    subgraph data[Data and messaging]
        pg[(PostgreSQL<br/>one database per service)]
        redis[(Redis cache)]
        mq{{RabbitMQ<br/>MassTransit}}
        minio[(MinIO / S3 API)]
    end

    auth --> pg
    product --> pg
    order --> pg
    payment --> pg
    customer --> pg
    report --> pg
    auth --> mq
    order --> mq
    payment --> mq
    product --> mq
    mq --> notif[NotificationService]
    mq --> report
    notif --> mail[Mailpit / SMTP]
    product --> minio
    customer --> minio
    auth --> redis
    product --> redis
```

**Observability plane** (optional overlay, see [Observability](#observability)):

```mermaid
flowchart LR
    svc["9 .NET services"] -->|"GET /metrics (pull, 15s)"| prom[Prometheus]
    svc -->|"spans via OTLP (push)"| tempo[Tempo]
    rmq[RabbitMQ metrics plugin] -->|scrape| prom
    docker[Docker container logs] --> alloy[Alloy collector]
    alloy -->|push| loki[Loki]
    tempo -->|"metrics derived from traces"| prom
    prom --> grafana[Grafana]
    loki --> grafana
    tempo --> grafana
```

Key design rules:

- **One public door.** Only the edge proxy is published in the production-style stack. Services, databases and brokers are reachable only on the private Docker network. Dev-only host ports live in `docker-compose.override.yml`.
- **Database per service**, each with its own least-privilege role.
- **Events over RabbitMQ** (MassTransit with the transactional outbox), so a broker outage does not stop the API from accepting requests.
- **Internal endpoints stay internal.** `/metrics` and `/health` (with their sub-paths) are blocked by name at the edge.

---

## Services

| Component | Responsibility |
|---|---|
| ApiGateway | Ocelot routing and JWT-protected API entry point |
| AuthService | Registration, login, JWT access tokens, refresh sessions, roles and permissions |
| ProductService | Product catalog, categories, product media, product events |
| CustomerService | Customer profiles, customer media |
| OrderService | Order creation, retrieval, lifecycle, order events |
| PaymentService | Payment records and status |
| ReportService | Dashboard, revenue and stock-snapshot reporting |
| NotificationService | Email notifications consumed from RabbitMQ |
| AggregatorService | Aggregated profile and dashboard data |
| CommonService | Shared library: data access, API responses, validation, caching, media, security, **health checks and metrics setup** |

---

## Technology stack

| Area | Technology |
|---|---|
| Backend | .NET 10 / ASP.NET Core, Entity Framework Core 10 |
| API gateway | Ocelot |
| Database | PostgreSQL 15 |
| Messaging | RabbitMQ + MassTransit (transactional outbox) |
| Cache | Redis 7 |
| Object storage | MinIO (S3-compatible) |
| Authentication | JWT Bearer, BCrypt |
| Email | MailKit / MimeKit; Mailpit for local development |
| Frontend | Angular 22 with SSR, NgRx, NG-ZORRO |
| Edge | nginx (unprivileged) |
| Containers | Docker, Docker Compose v2 |
| Metrics | OpenTelemetry (.NET) 1.21, Prometheus 3.16 |
| Logs | Grafana Alloy 1.22, Loki 3.7 |
| Traces | OpenTelemetry (.NET) 1.21, Tempo 3.1 |
| Dashboards | Grafana 13 |

---

## Repository layout

```text
.
├── ApiGateway/  AuthService/  ProductService/  CustomerService/
├── OrderService/  PaymentService/  ReportService/
├── NotificationService/  AggregatorService/
├── CommonService/                      # shared library (health + metrics extensions live here)
├── nexora-frontend/                    # Angular 22 SSR app (Dockerfile, server.ts)
├── docker/
│   ├── dotnet-service/Dockerfile       # one Dockerfile for every .NET service (--build-arg SERVICE=...)
│   ├── migrations/Dockerfile           # EF migration bundles (one-shot jobs)
│   ├── postgres/init/                  # creates the per-service databases and roles on a fresh volume
│   ├── postgres/reconcile-roles.sh     # reconciles service-role passwords on every Compose startup
│   ├── edge/nginx.conf                 # reverse proxy rules
│   ├── prometheus/prometheus.yml       # scrape targets
│   ├── loki/loki-config.yml            # log store (7-day retention)
│   ├── alloy/config.alloy              # log collector pipeline
│   ├── tempo/tempo.yml                 # trace store (OTLP receivers, metrics-generator)
│   └── grafana/provisioning/           # datasources as code
├── docker-compose.yml                  # production-style stack (no host ports except the edge)
├── docker-compose.override.yml        # local-development ports (loaded automatically)
├── docker-compose.monitoring.yml       # observability overlay (Prometheus, Grafana, Loki, Alloy)
├── azure-pipelines.yml                 # YAML CI: build, test, publish and sign the release artifact
├── azure-pipelines-cd.yml              # YAML CD: verify artifact and deploy to Windows IIS
├── scripts/
│   ├── set-dev-secrets.ps1 / .sh       # fills .NET user-secrets from .env
│   └── run-local.ps1                   # builds once and starts all services on the host
├── 1.docs/                             # design notes, guides, Postman collection (English)
├── Nexora_Smoke_tests.ps1 / .md        # automated + manual verification
├── .env.example  .gitattributes  global.json  MicroserviceShop.slnx
└── README.md
```

---

## Quick start (Docker Compose)

### Prerequisites

- Docker Desktop with Docker Compose v2 (WSL2 backend on Windows). The core stack idles at roughly 2 GB and the observability overlay adds roughly 1 GB (measured before Tempo was added); allow **8 GB or more** for Docker
- About **10 GB** of free disk for images and build cache
- .NET 10 SDK (only for host builds) and Node.js 24.23.x with **npm 11** (only for local frontend development; this matches the Docker image. `npm ci` fails on npm 10 because the lockfile is not in sync with it)
- PowerShell for the smoke-test and helper scripts

### 1. Configure the environment

```powershell
Copy-Item .env.example .env        # bash: cp .env.example .env
```

Edit `.env` and replace every `change_me` with a strong, unique value (database passwords, RabbitMQ, Redis, MinIO, JWT secrets, the initial admin password). `.env` is ignored by Git. Never commit real credentials. See the [Configuration reference](#configuration-reference).

### 2. Start the core stack

```powershell
docker compose config --quiet      # validates the files and that every required variable is set
docker compose up -d --build
docker compose ps
```

The first build takes several minutes. Startup is ordered by health: infrastructure, then the one-shot PostgreSQL role-reconciliation job, six one-shot **migration jobs** (they exit with code 0), then the services, gateway, frontend and edge. Everything should reach `(healthy)` in about a minute.

Open **http://localhost:8088** (the edge proxy).

### 3. Start the core stack with monitoring (optional)

The observability stack is an overlay file. Passing `-f` disables Compose's automatic override file, so list all three:

```powershell
docker compose -f docker-compose.yml -f docker-compose.override.yml -f docker-compose.monitoring.yml up -d --build
```

The default scrape config, `prometheus.yml`, targets Windows/IIS services. To scrape the .NET containers instead, set `PROMETHEUS_CONFIG=prometheus.docker.yml` in `.env` and restart Prometheus; the Docker config uses Compose service names.

To avoid typing this, set `COMPOSE_FILE` in your (untracked) `.env`:

```text
# Windows uses ";" as the separator, Linux/macOS use ":"
COMPOSE_FILE=docker-compose.yml;docker-compose.override.yml;docker-compose.monitoring.yml
```

Grafana requires `GRAFANA_ADMIN_PASSWORD` in `.env` (it refuses the default `admin/admin`). To send traces to Tempo, also set `OTEL_EXPORTER_OTLP_ENDPOINT=http://tempo:4318` in `.env`; with it unset, trace export is off and nothing else changes.

### 4. Demo data

A fresh database contains the admin user, roles/permissions and 15 sample orders, but **no products or categories**. ProductService seeds a demo catalog **only when `ASPNETCORE_ENVIRONMENT=Development`**. For a local demo, add this to `.env` and recreate the stack:

```text
ASPNETCORE_ENVIRONMENT=Development
```

Development mode also enables Swagger and verbose error details, so never use it for anything exposed beyond your machine. A repeatable seed job for non-development environments is on the backlog.

### Useful commands

```powershell
docker compose ps                                  # service state
docker compose logs -f apigateway authservice      # follow selected logs (JSON lines)
docker compose restart paymentservice              # restart one service
docker compose down                                # stop; KEEPS data volumes
```

> **Never add `-v` to `docker compose down`** unless you intend to delete the PostgreSQL, Redis, MinIO (and, with the overlay, Prometheus/Grafana/Loki) volumes.

---

## Endpoints and ports

All host ports are bound to `127.0.0.1` only.

| Component | Endpoint | Notes |
|---|---|---|
| **Application (edge proxy)** | http://localhost:8088 | The only entry point in the production-style stack. Port from `EDGE_PORT` (compose default 8080; `.env.example` sets 8088) |
| API Gateway (direct) | http://localhost:5000 | Dev override only |
| Mailpit inbox | http://localhost:8025 | Local SMTP is `localhost:1025` |
| RabbitMQ AMQP / UI | `localhost:5600` / http://localhost:15673 | Dev override only |
| PostgreSQL | `localhost:5555` | Dev override only |
| Redis | `localhost:6379` | Dev override only |
| MinIO API / console | http://localhost:9000 / http://localhost:9001 | Dev override only |
| Prometheus | http://localhost:9090 | Monitoring overlay |
| Grafana | http://localhost:3030 | Monitoring overlay; user `admin`, password from `.env` |
| Loki (host collector only) | http://localhost:13100 | Loopback-only push endpoint for the native Windows Event Log collector |
| Alloy UI | http://localhost:12345 | Monitoring overlay; shows the log pipeline graph |
| Tempo | not published | Private network only: query API `tempo:3200`, OTLP `tempo:4317` (gRPC) and `tempo:4318` (HTTP). Use it through Grafana |

The Angular dev server (`npm start`) still uses http://localhost:4200 and talks to the gateway on `localhost:5000`; the containerized frontend is reached through the edge.

---

## Observability

Metrics, logs and traces are implemented. Alerting is next on the roadmap.

### Metrics (Prometheus + OpenTelemetry)

Every .NET service exposes `GET /metrics` on its container port. Prometheus scrapes 9 services plus itself and RabbitMQ (built-in plugin) every 15 seconds, keeps **7 days or 2 GB** (whichever comes first), and adds a `service` label to every series.

What is collected: HTTP server request rate/errors/latency, Kestrel, .NET runtime (GC, heap, thread pool, exceptions), outgoing HTTP, EF Core and Npgsql (`db_client_*`), MassTransit.

Open **Status → Targets** in Prometheus: all 15 configured targets should be `UP`, including all nine entries in the `dotnet` job and the Loki/Alloy monitoring targets. Example queries (Prometheus or Grafana **Explore**):

| Signal | PromQL |
|---|---|
| Request rate per service | `sum by (service) (rate(http_server_request_duration_seconds_count[1m]))` |
| 5xx error ratio per service | `sum by (service) (rate(http_server_request_duration_seconds_count{http_response_status_code=~"5.."}[5m])) / sum by (service) (rate(http_server_request_duration_seconds_count[5m]))` |
| p95 latency per service | `histogram_quantile(0.95, sum by (le, service) (rate(http_server_request_duration_seconds_bucket[5m])))` |
| Messages waiting in RabbitMQ | `sum(rabbitmq_queue_messages_ready)` |
| Is a target alive? | `up` |

### Logs (Alloy + Loki)

Services write **one JSON object per line** to stdout (including `TraceId`/`SpanId` in the scopes). **Alloy** discovers the project's containers through the Docker API, labels them (`service`, `container`, `level`, `environment`) and pushes them to **Loki**, which keeps 7 days. Health-probe and Prometheus-scrape request lines are dropped at the collector, and EF Core SQL commands log at `Warning` and above, so real events are not buried.

Grafana provisions ten dashboards in the **Nexora Operations** folder:

- **Nexora Operations** — service availability, HTTP traffic/latency, exceptions, and Windows host metrics.
- **Nexora Application Health** — .NET availability, request rate, 5xx ratio, p95 latency, and exceptions.
- **Nexora Dependency Health** — Prometheus target health and RabbitMQ availability/backlog.
- **Nexora Logs & Audit Triage** — application/IIS log search, auth/access-related text search, error/denial trends, and sanitized IIS Failed Request Tracing summaries. These are log-derived indicators, not a tamper-proof security audit trail.
- **Nexora IIS Request Logs** — IIS W3C request lines plus 4xx/5xx trends.
- **Nexora Application Logs** — per-service log volume, error/exception trends, and searchable application events.
- **Nexora Windows Event Viewer** — Windows Application and System warnings/errors from a native host Alloy service.
- **Nexora IIS Failed Request Tracing** — FREB status/failure trends and sanitized request trace summaries.
- **Nexora Windows Performance Counters** — Windows uptime, CPU, memory, disk, network, service states, and exporter scrape health from `windows_exporter`.
- **Nexora Production Troubleshooting** — a guided sequence linking symptoms to IIS logs, Event Viewer, FREB, application logs, performance counters, and root-cause correlation.

In IIS/Windows mode, the container Alloy collector tails application files matching `C:\ProgramData\Nexora\logs\<Service>\*.log` and IIS W3C access logs from Nexora's `W3SVC2`–`W3SVC11` site folders. The .NET services write structured JSON at `Information` and above to `service-*.log`; files roll daily or at 10 MiB and expire after seven days (with a 14-file safety cap per service). The CD pipeline creates each service directory and grants its matching IIS application-pool identity Modify access to that service's directory. The `NexoraFrontend` NSSM service writes timestamped stdout/stderr logs with 10 MiB rotation. On first discovery, Alloy starts application and IIS file collection at each file's current end; after that, its persistent positions resume collection across restarts. IIS files older than 24 hours are ignored to avoid backfilling old access records. Before sending W3C logs to Loki, it retains request path, client IP, method, status and duration, while omitting query strings, usernames, user-agent and referrer fields.

**Distributed traces** are sent to Tempo over OTLP/HTTP. The monitoring Compose overlay configures the nine containerized .NET services to use `http://tempo:4318`. The IIS CD pipeline configures the same services to use `http://127.0.0.1:4318`; keep the local monitoring stack's Tempo port published on that loopback address, or override `monitoringOtlpEndpoint` in the pipeline for another reachable endpoint. The pipeline's `traceSamplingRatio` defaults to `1.0`; lower it (for example, `0.1`) for high-traffic production systems. After deployment/recreating services, make a business request and verify that its trace appears in Grafana's Tempo datasource. The frontend SSR process is not currently instrumented for distributed tracing.

The IIS CD pipeline currently enables the built-in 25-item demo catalog for this demo/test deployment. Demo categories and products are added only when the product table is empty; if it already contains any products, seeding is skipped. Set `productCatalogSeedDemoData` to `false` before deploying this pipeline to a real production inventory.

For **Windows Event Viewer**, the Dockerized Alloy process cannot read the Windows host's Event Log API. Install the native Windows Alloy service and use [`docker\alloy\windows-eventlog.alloy`](docker/alloy/windows-eventlog.alloy) to collect warning/error/critical events from the Application and System channels. The native collector sends to Loki at `127.0.0.1:13100`; the monitoring overlay binds that endpoint to loopback only. Install and configure it from elevated PowerShell:

```powershell
winget install --id GrafanaLabs.Alloy --exact --source winget --accept-source-agreements --accept-package-agreements
New-Item -ItemType Directory -Force -Path 'C:\ProgramData\GrafanaLabs\Alloy\bookmarks' | Out-Null
Copy-Item .\docker\alloy\windows-eventlog.alloy `
  "$env:ProgramFiles\GrafanaLabs\Alloy\config.alloy" -Force
Restart-Service -Name Alloy
Get-Service -Name Alloy
```

If native Alloy is already installed with another configuration, merge the two `loki.source.windowsevent` components and Loki writer into that configuration rather than replacing it. The source excludes structured `EventData` and `UserData`, but includes rendered event messages, which can still contain sensitive details; restrict Grafana access and keep the Loki listener loopback-only.

**IIS Failed Request Tracing (FREB)** is collected separately when enabled on IIS. On Windows Server, install the tracing feature with `Install-WindowsFeature Web-Http-Tracing` (on Windows client editions, enable **IIS > World Wide Web Services > Health and Diagnostics > Tracing** in Windows Features). In IIS Manager, enable **Failed Request Tracing** on each Nexora site you want to diagnose, then add a rule for status codes `500-599`; select the `WWW Server` provider and the `RequestNotifications`, `Module`, and `Rewrite` areas at `Verbose` level. Keep the trace count/size bounded and restrict access to the raw files under `C:\inetpub\logs\FailedReqLogFiles`.

The monitoring overlay mounts that directory read-only. Alloy reads recent XML files from W3SVC site IDs 2-11 (edit the glob in `docker\alloy\config.alloy` if your IIS site IDs differ), then sends only a sanitized summary to Loki: status, trigger status, method, path without query string, failure reason, duration, and site ID. Raw XML, usernames, request headers, and query strings are not sent to Loki. The **Nexora Logs & Audit Triage** dashboard includes FREB counts and sanitized event details. No events appear until IIS FREB is enabled and a request matches a configured tracing rule.

The default IIS application log root is `C:\ProgramData\Nexora\logs`. To override it, set `NEXORA_WINDOWS_LOG_DIR` as a machine environment variable for IIS and set the same value in `.env` for Alloy's read-only bind mount; recycle the application pools and recreate the monitoring services after changing the path. On Docker deployments, Alloy collects service JSON logs directly from container stdout/stderr. Use `docker compose ... logs alloy`, the native **Alloy** Windows Service status, and the Alloy UI at `http://localhost:12345` to check collection and delivery.

In Grafana **Explore → Loki**:

| Goal | LogQL |
|---|---|
| Everything from one service | `{service="authservice"}` |
| Warnings from a service | `{service=~"(?i)authservice", level="Warning"}` |
| Text search across all services | `{service=~".+"} \|= "error"` |
| Error count per service (log-based metric) | `sum by (service) (count_over_time({service=~".+", level="Error"} [5m]))` |

Keep labels **low-cardinality** (service, level). Search everything else at query time with `| json`.

### Traces (Tempo + OpenTelemetry)

A **trace** is one request followed across services; it is made of **spans** (the gateway handling it, a service handling it, a SQL command, a message published to RabbitMQ). The gateway starts the trace and passes the trace ID to each service in the W3C `traceparent` header; MassTransit carries it through RabbitMQ message headers, so an asynchronous hop (Auth, then RabbitMQ, then Notification) stays in the same trace.

- **Instrumented:** incoming HTTP (ASP.NET Core), outgoing HTTP, SQL commands (Npgsql) and MassTransit publish/consume. Health probes and `/metrics` scrapes are excluded so real requests are not buried.
- **Transport:** every service pushes spans over OTLP/HTTP to Tempo. Export is **off unless** `OTEL_EXPORTER_OTLP_ENDPOINT` is set (compose passes it to all nine services from `.env`).
- **Sampling:** `OTEL_TRACES_SAMPLER=parentbased_traceidratio` with `OTEL_TRACES_SAMPLER_ARG` (default `1.0`, keep every trace). Lower it (for example `0.1`) under real load.
- **Storage:** Tempo keeps data on the local filesystem; in AWS the same config points at S3.
- **Derived metrics:** Tempo's metrics-generator writes service-graph and span metrics to Prometheus (`traces_service_graph_request_total`, `traces_spanmetrics_calls_total`, `traces_spanmetrics_latency_*`), which powers Grafana's **Service Graph**.

In Grafana **Explore → Tempo**:

| Goal | How |
|---|---|
| Find recent traces | **Search**, Service Name = `ApiGateway`, run the query, open a trace to see the waterfall |
| Search by condition | TraceQL, for example `{ resource.service.name = "AuthService" && duration > 200ms }` |
| See which services call which | Query type **Service Graph** |
| Jump from a span to its logs | **Logs for this span** (searches Loki for the trace ID) |
| Jump from a log line to its trace | In **Explore → Loki**, expand a line and use **View trace** next to the `TraceID` field |

**Search lag:** a new trace becomes *searchable* after roughly 30 seconds, but looking it up **by trace ID** is immediate. To test the pipeline without waiting, send a request with your own trace ID and fetch it directly:

```powershell
$tid = -join ((1..32) | ForEach-Object { '{0:x}' -f (Get-Random -Maximum 16) })
curl.exe -s -o NUL -H "traceparent: 00-$tid-0123456789abcdef-01" http://localhost:8088/api/v1/categories/dropdown
docker compose exec alloy bash -c "exec 3<>/dev/tcp/tempo/3200 && printf 'GET /api/traces/$tid HTTP/1.0\r\nHost: x\r\n\r\n' >&3 && head -n1 <&3"
```

`HTTP/1.0 200 OK` means the trace reached Tempo.

### Security notes for observability

- `/metrics` is for the private network only; the edge returns 404 for `/metrics` and `/health` (and their sub-paths). Tempo's OTLP and query ports are not published to the host.
- Alloy mounts the Docker socket to discover containers, which is root-equivalent on the host. **Local development only.** On Kubernetes/AWS the agent reads pod log files instead.
- Grafana's admin password is required from the environment, never defaulted.

---

## Health checks

Every .NET service exposes `/health/live` and `/health/ready`. The gateway answers these before Ocelot routing: `/health/live` checks only the gateway process, while `/health/ready` probes the unique downstream hosts in its Ocelot routes and returns HTTP 503 if any are unavailable.

| Endpoint | Question | Used for |
|---|---|---|
| `/health/live` | Is the process responsive? Runs no dependency checks | Restart decisions |
| `/health/ready` | Can it serve traffic? | Container health, startup ordering, load balancers |

Readiness semantics:

| Dependency down | Result | Reasoning |
|---|---|---|
| PostgreSQL | `Unhealthy` (HTTP 503) | Service cannot do its job |
| Redis | `Degraded` (HTTP 200) | Redis is only a cache; services fall back to the database |
| RabbitMQ (consumer services) | `Degraded` (HTTP 200) | The API still serves; events wait in the transactional outbox |

The readiness response is detailed JSON (including broker host and user). **Keep it internal**: it is never routed through the gateway or edge.

---

## Container and edge design

**Shared Dockerfile.** `docker/dotnet-service/Dockerfile` builds any service (`--build-arg SERVICE=AuthService`). Multi-stage build; `.csproj` files are restored first so the restore layer is cached; the shared NuGet cache mount uses `sharing=locked` because Compose builds services in parallel; `dotnet` runs as PID 1 so it receives `SIGTERM`.

**Hardening** (all .NET services, the frontend, and the edge where applicable): non-root user, read-only root filesystem with a `tmpfs` `/tmp`, `cap_drop: ALL`, `no-new-privileges`, CPU and memory limits (512 MB per .NET service; measured use is roughly 90-155 MB).

**Migrations.** Six one-shot jobs apply EF migration bundles (`migrate-*`). Services start only after their job completes successfully. Auto-migrate inside the app is opt-in (`Database__AutoMigrate=true`).

**Edge proxy** (`docker/edge/nginx.conf`, unprivileged nginx):

- `/api/*` goes to the gateway; everything else to the Angular SSR server.
- Forwards `X-Forwarded-For/Proto/Host`; services honor them (`ASPNETCORE_FORWARDEDHEADERS_ENABLED`).
- `client_max_body_size 20m`, hidden version, baseline security headers.
- Blocks `/metrics` and `/health` (and their sub-paths) by name; the edge's own `/healthz` stays available.

**Frontend.** The production build calls a relative `/api/v1` (same origin, so no CORS). Static prerendering is disabled because product pages require live API data; requests are rendered at runtime instead. During server-side rendering, an HTTP interceptor sends `/api/*` calls straight to the gateway over the private network (`API_INTERNAL_URL`). HTML is served `no-cache`; only content-hashed assets are cached for a year. SSR renders only for hostnames listed in `NG_ALLOWED_HOSTS`. Products without an image show a bundled local placeholder instead of a third-party image host.

---

## Configuration reference

Set in `.env` (see `.env.example`). Names only; never commit values.

| Group | Variables |
|---|---|
| PostgreSQL | `POSTGRES_PASSWORD`, `AUTH_DB_PASSWORD`, `CUSTOMER_DB_PASSWORD`, `ORDER_DB_PASSWORD`, `PAYMENT_DB_PASSWORD`, `PRODUCT_DB_PASSWORD`, `REPORT_DB_PASSWORD` |
| Messaging / cache | `RABBITMQ_DEFAULT_USER`, `RABBITMQ_DEFAULT_PASS`, `REDIS_PASSWORD` |
| Object storage | `MINIO_ROOT_USER`, `MINIO_ROOT_PASSWORD`, `MINIO_BUCKET_NAME` |
| JWT | `JWT_SECRET_KEY`, `JWT_REFRESH_SECRET_KEY`, `JWT_ISSUER`, `JWT_AUDIENCE` |
| Email | `SMTP_HOST`, `SMTP_PORT`, `SMTP_SECURITY`, `SMTP_USERNAME`, `SMTP_PASSWORD`, `SMTP_FROM_EMAIL`, `SMTP_FROM_NAME` |
| Admin bootstrap | `NEXORA_ADMIN_EMAIL`, `NEXORA_ADMIN_PASSWORD` |
| Edge / frontend | `EDGE_PORT`, `NG_ALLOWED_HOSTS` |
| Monitoring | `GRAFANA_ADMIN_PASSWORD` (required with the overlay), `GRAFANA_ADMIN_USER`, `PROMETHEUS_CONFIG`, `PROMETHEUS_PORT`, `GRAFANA_PORT`, `ALLOY_PORT` |
| Tracing | `OTEL_EXPORTER_OTLP_ENDPOINT` (set to `http://tempo:4318` to export; unset = off), `OTEL_TRACES_SAMPLER_ARG` (sampling ratio, default `1.0`) |
| Runtime | `ASPNETCORE_ENVIRONMENT` (defaults to `Production`; `Development` enables demo seeding and Swagger) |

Compose fails fast (`${VAR:?...}`) if a required value is missing. The initial ADMIN account is created by the AuthService bootstrapper when none exists.

**Variable precedence.** A variable exported in your shell overrides `.env`, which overrides the default written in the compose file. If a service starts in an unexpected mode, check `$env:ASPNETCORE_ENVIRONMENT` in that terminal.

---

## Run the services on the host (no app containers)

Fastest loop for debugging. Infrastructure stays in Docker; the nine services run with `dotnet run`.

```powershell
docker compose down                                                   # free the app ports (keeps data)
docker compose up -d postgres rabbitmq redis minio mailpit
"auth","customer","order","payment","product","report" | ForEach-Object { docker compose run --rm "migrate-$_" }
.\scripts\set-dev-secrets.ps1                                         # writes user-secrets from .env
.\scripts\run-local.ps1                                               # builds once, opens one window per service
```

`set-dev-secrets` reads `.env`, so host and Docker runs share one source of truth (same database names and roles). Run `.\scripts\set-dev-secrets.sh` on Linux/macOS. Ports: gateway 5000, Auth 5017, Product 5165, Customer 5123, Order 5121, Payment 5205, Report 5207, Notification 5081, Aggregator 5190.

Frontend development:

```powershell
Set-Location .\nexora-frontend
npm ci
npm start        # http://localhost:4200, calls the gateway on localhost:5000
```

---

## IIS hosting and Azure DevOps YAML deployment

Nexora supports two hosting modes:

1. **Docker Compose application mode:** the frontend, gateway and .NET services run as containers behind the nginx edge proxy. This remains useful for local development and container-based testing.
2. **IIS application mode (current Windows deployment):** IIS hosts the frontend site and the nine backend services. Docker is retained for infrastructure and monitoring; the application services are not deployed as Docker containers in this mode.

### IIS application topology

```mermaid
flowchart TB
    browser["Browser"] -->|"HTTPS"| iis["Windows IIS"]
    iis -->|"Website / static browser assets"| angular["Angular frontend"]
    angular -->|"SSR requests"| node["NexoraFrontend Windows service`nNode.js SSR :8101"]
    browser -->|" /api/* "| gateway["ApiGateway :5000"]
    node -->|"Server-side API calls"| gateway

    gateway --> auth["AuthService :5017"]
    gateway --> customer["CustomerService :5123"]
    gateway --> product["ProductService :5165"]
    gateway --> order["OrderService :5121"]
    gateway --> payment["PaymentService :5205"]
    gateway --> report["ReportService :5207"]
    gateway --> notification["NotificationService :5081"]
    gateway --> aggregator["AggregatorService :5190"]

    subgraph docker["Docker infrastructure and monitoring"]
      postgres[("PostgreSQL")]
      redis[("Redis")]
      rabbit[["RabbitMQ"]]
      minio[("MinIO / S3-compatible storage")]
      mailpit["Mailpit / SMTP"]
      prometheus["Prometheus"]
      loki["Loki"]
      alloy["Grafana Alloy"]
      tempo["Tempo"]
      grafana["Grafana"]
      exporter["Windows Exporter"]
    end

    auth --> postgres
    customer --> postgres
    product --> postgres
    order --> postgres
    payment --> postgres
    report --> postgres
    auth --> redis
    product --> redis
    product --> minio
    customer --> minio
    auth --> rabbit
    order --> rabbit
    payment --> rabbit
    product --> rabbit
    rabbit --> notification
    notification --> mailpit

    gateway -. metrics .-> prometheus
    auth -. metrics .-> prometheus
    customer -. metrics .-> prometheus
    product -. metrics .-> prometheus
    order -. metrics .-> prometheus
    payment -. metrics .-> prometheus
    report -. metrics .-> prometheus
    notification -. metrics .-> prometheus
    aggregator -. metrics .-> prometheus
    exporter --> prometheus
    alloy --> loki
    tempo --> grafana
    loki --> grafana
    prometheus --> grafana
```

### IIS sites and application pools

The CD deployment expects ten IIS sites and their corresponding application pools:

| IIS site | Application pool |
|---|---|
| `Nexora` | `NexoraWebPool` |
| `Nexora-AuthService` | `Nexora-AuthPool` |
| `Nexora-CustomerService` | `Nexora-CustomerPool` |
| `Nexora-ProductService` | `Nexora-ProductPool` |
| `Nexora-OrderService` | `Nexora-OrderPool` |
| `Nexora-PaymentService` | `Nexora-PaymentPool` |
| `Nexora-ReportService` | `Nexora-ReportPool` |
| `Nexora-NotificationService` | `Nexora-NotificationPool` |
| `Nexora-AggregatorService` | `Nexora-AggregatorPool` |
| `Nexora-ApiGateway` | `Nexora-ApiGatewayPool` |

The nine backend services are deployed beneath `C:\inetpub\Nexora\Services`. The frontend browser assets are deployed to `C:\inetpub\Nexora\Static-Staging`.

### Angular SSR hosting

The frontend has separate static and server-side rendering deployment locations:

| Component | Location / runtime |
|---|---|
| Browser assets | `C:\inetpub\Nexora\Static-Staging` |
| SSR application | `C:\ProgramData\Nexora\FrontendSSR` |
| Windows service | `NexoraFrontend` |
| Process manager | NSSM |
| NSSM application directory | `C:\ProgramData\Nexora\FrontendSSR` |
| NSSM application parameters | `dist\server\server.mjs` |
| Node.js executable | `C:\Program Files\nodejs\node.exe` |
| SSR listener | `127.0.0.1:8101` |
| SSR health endpoint | `http://127.0.0.1:8101/healthz` |

IIS serves the website and routes application traffic. The `NexoraFrontend` Windows service runs the Node.js Angular SSR server from the deployed `dist\server\server.mjs` entrypoint. Server-side API requests use the internal API Gateway endpoint.

### Docker responsibilities in IIS mode

Docker continues to host the shared infrastructure and observability services:

| Area | Components |
|---|---|
| Relational database | PostgreSQL 15 |
| Cache | Redis 7 |
| Messaging | RabbitMQ 3 |
| Object/media storage | MinIO |
| Local SMTP testing | Mailpit |
| Metrics | Prometheus |
| Logs | Grafana Alloy and Loki |
| Distributed traces | OpenTelemetry and Tempo |
| Dashboards | Grafana |
| Windows host metrics | Windows Exporter |

The monitoring configuration scrapes the Windows-hosted services through `host.docker.internal` and the configured service ports. Alloy reads application `.log` files and sanitized IIS W3C access logs through read-only bind mounts. Native Alloy is still required for Windows Event Log collection, and IIS Failed Request Tracing must be enabled per site; the Docker Alloy container cannot replace either host feature. Grafana brings metrics, logs and traces together. Alerting is intentionally not included in the current deployment scope.

### Azure DevOps YAML CI/CD

Two pipeline definitions implement the build and deployment workflow:

| File | Responsibility |
|---|---|
| `azure-pipelines.yml` | CI: restore/build .NET, run unit tests, build Angular SSR, publish nine services, create and sign the release artifact |
| `azure-pipelines-cd.yml` | CD: validate artifact, preflight IIS, deploy services/frontend/SSR, apply database and SMTP configuration, and verify application health |

**Pipeline trigger policy**

Both YAML pipelines are configured for **manual execution only**. The CI definition uses `trigger: none` and `pr: none`, so pushes and pull requests do not start CI automatically. The CD definition also uses `trigger: none` and `pr: none`; its pipeline-resource trigger is disabled as well, so a successful CI run does not automatically start deployment. No branch is configured for automatic pipeline execution. You can add branch, path, PR or pipeline-resource triggers later when that policy is intentionally changed.

**CI workflow**

1. Is manually queued in Azure DevOps on the branch and commit you choose, using a Microsoft-hosted Windows agent.
2. Restores and builds `MicroserviceShop.slnx`.
3. Runs `tests/Nexora.UnitTests/Nexora.UnitTests.csproj`.
4. Builds the Angular production SSR application using Node.js 24.23.x / npm 11.
5. Publishes the nine backend services and frontend runtime files into the release layout.
6. Creates `Nexora-CI.zip` and a package manifest containing the build identity, source revision and SHA256 package hash.
7. Signs the exact manifest bytes using RSA-3072/SHA256 and publishes the ZIP, manifest, signature and public key as the `Nexora-CI` artifact.

The CD pipeline validates the package hash and RSA signature against the pinned public-key fingerprint before deployment. This detects package corruption or an artifact that was not signed by the expected release key.

**CD workflow**

1. Is manually started; it does not automatically deploy on a source commit.
2. Downloads the `Nexora-CI` artifact from the `Nexora-CI-YAML` pipeline resource.
3. Verifies the package structure, manifest, source/build identity, SHA256 hash and RSA signature.
4. Checks the deployment agent identity, IIS sites/pools, required directories and deployment inputs.
5. Deploys the nine service packages and frontend browser files.
6. Deploys the Angular SSR runtime to the existing `NexoraFrontend` NSSM service.
7. Applies database connection settings and the ProductService downstream URL to the relevant IIS service configurations.
8. Applies SMTP settings to NotificationService.
9. Runs IIS diagnostics and application health checks.

The CD pipeline targets the Azure DevOps environment `Nexora-IIS-Deployment` and variable group `Nexora-IIS-CD-Production`. The IIS agent pool is selected through `NEXORA_IIS_AGENT_POOL`. Secret values are supplied through the variable group and are not written to the README or pipeline output.

The variable group must define `NEXORA_SMTP_HOST`, `NEXORA_SMTP_PORT`, `NEXORA_SMTP_SECURITY`, and `NEXORA_SMTP_FROM_EMAIL`. If the SMTP provider requires authentication, also define `NEXORA_SMTP_USERNAME` and `NEXORA_SMTP_PASSWORD` as secret variables; configure both or neither. CD maps these values to the `Smtp__*` environment keys consumed by NotificationService.

**Deployment verification endpoints**

| Component | Health endpoint |
|---|---|
| AuthService | `http://127.0.0.1:5017/health/live` |
| CustomerService | `http://127.0.0.1:5123/health/live` |
| ProductService | `http://127.0.0.1:5165/health/live` |
| OrderService | `http://127.0.0.1:5121/health/live` |
| PaymentService | `http://127.0.0.1:5205/health/live` |
| NotificationService | `http://127.0.0.1:5081/health/live` |
| AggregatorService | `http://127.0.0.1:5190/health/live` |
| ReportService | `http://127.0.0.1:5207/health/live` |
| ApiGateway | `http://127.0.0.1:5000/health/live` |
| Frontend SSR process | `http://127.0.0.1:8101/healthz` |
| Public website | `https://nexora.local/` |
| Products API through IIS | `https://nexora.local/api/v1/products` |

**Current delivery status:** the YAML CI pipeline has succeeded, and the YAML CD deployment to IIS has completed successfully. These are the latest user-confirmed pipeline outcomes. A successful pipeline run confirms the pipeline tasks and configured health checks completed; it does not by itself certify load capacity, disaster recovery, security compliance or every business workflow.

### Related pipeline files

- [Azure DevOps CI YAML](azure-pipelines.yml)
- [Azure DevOps CD YAML](azure-pipelines-cd.yml)
- [Docker infrastructure](docker-compose.yml)
- [Docker local-development overrides](docker-compose.override.yml)
- [Docker monitoring overlay](docker-compose.monitoring.yml)

## Authentication and API

Through the edge, the API base URL is `http://localhost:8088/api/v1` (direct gateway: `http://localhost:5000/api/v1`).

- `POST /api/v1/auth/login`, `GET /api/v1/auth/account`, plus registration, OTP verification, refresh, logout, password reset and email update.
- Authenticated calls use `Authorization: Bearer <access token>`; session refresh uses a refresh-token cookie.
- JWT issuer/audience defaults are in `.env.example` (`Nexora.Identity`, `Nexora.Api`). Use unique signing secrets outside local development.

A Postman collection is in the repository root and `1.docs/`.

---

## Testing

The solution includes the `Nexora.UnitTests` project. Run its unit and regression tests with:

```powershell
dotnet test MicroserviceShop.slnx
```

`Nexora_Smoke_tests.ps1` separately runs non-destructive checks: frontend routes, gateway reachability, unauthenticated protection, and ADMIN (and optionally USER) API access. `Nexora_Smoke_tests.md` is the manual checklist.

The frontend has no configured unit-test target; validate its dependencies and production SSR build with `npm ci` and `npm run build` from `nexora-frontend`.

```powershell
# Everything through the edge (UI and API from one origin)
.\Nexora_Smoke_tests.ps1 -SkipDocker -BaseUrl "http://localhost:8088" -FrontendUrl "http://localhost:8088"

.\Nexora_Smoke_tests.ps1 -UserEmail "user@example.com"   # add USER-vs-ADMIN authorization checks
.\Nexora_Smoke_tests.ps1 -SkipLogin                       # no credential prompt
```

On Windows PowerShell you may need `Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass` first. Reports go to `test-results/` (ignored by Git); passwords and tokens are never written to them.

The Azure DevOps CI pipeline runs the .NET unit-test project as part of the build. The PowerShell smoke tests remain separate runtime checks against a running application; they are not a substitute for the pipeline's build-time tests.

---

## Production-readiness status

**Done**

- Single public entry point; services not published; internal endpoints blocked at the edge
- Hardened, non-root, read-only containers with resource limits; one shared Dockerfile
- Readiness-driven startup; migrations as one-shot jobs; auto-migrate opt-in
- Production mode by default; forwarded-headers handling enabled (end-to-end cookie behaviour still to be verified once TLS is in place)
- Metrics (Prometheus/OpenTelemetry), structured logs (Alloy/Loki) and distributed traces (Tempo) in Grafana, with trace-to-log links in both directions
- Reproducible clean-room rebuild verified (no volumes, cold build cache)

<details>
<summary><strong>Open items and backlog</strong> (click to expand)</summary>

| Area | Item |
|---|---|
| Security | No rate limiting yet (planned at the edge for login/register/OTP); gateway CORS is hard-coded to localhost origins (now unneeded for same-origin, to be made configurable); all services share one symmetric JWT secret (asymmetric signing planned); refresh endpoint is a `GET`; services fall back to `guest/guest` RabbitMQ credentials if the settings are missing instead of failing |
| Delivery | YAML CI/CD is implemented for signed artifact creation and IIS deployment. Dependency and image scanning are not yet part of this pipeline |
| Images | Third-party image tags are not yet pinned to digests; MinIO image is a community fork (S3 replaces it in AWS) |
| Frontend | Unknown URLs return HTTP 200 ("soft 404"); `npm ci` fails on npm 10 (lockfile not in sync), so use Node 24 / npm 11 |
| Data | Startup seeding of the admin user runs in every replica (move to a job); demo data is Development-only; `1.docs/SeedData.sql` is a legacy manual script that targets old database names and truncates tables |
| Observability | Alert rules/Alertmanager, dashboards as code, Postgres/Redis/nginx exporters; `/health/ready` returns verbose JSON (keep internal); MassTransit health option is configured in only two of seven services |
| Language | Some code comments in `CommonService` and the Postman collection are still Vietnamese |
| TLS | No TLS yet; the refresh-cookie `Secure` flag must be verified end to end once HTTPS is in front |

</details>

---

## Roadmap

| Phase | Scope | Status |
|---|---|---|
| 1 | Run locally; single `.env`-driven configuration | Done |
| 2 | Docker: hardened images, compose, health checks, edge proxy, frontend fixes | Done |
| 3 | Observability: metrics, logs, traces | Done |
| 3.4 | Distributed tracing (Tempo) | Done |
| 3.5 | Alerting (Alertmanager; email locally, SNS in AWS) | Next |
| 3.6 | Dashboards as code; Postgres, Redis and nginx exporters | Planned |
| 4 | Azure DevOps YAML CI and IIS-targeted CD | Done |
| 5 | CI/CD with Jenkins | Planned |
| 6 | Kubernetes locally (manifests, then Helm/Kustomize, probes, HPA) | Planned |
| 7 | GitOps with Argo CD | Planned |
| 8 | Terraform on AWS (VPC, subnets, SGs, NACLs, IAM, ECR, remote state) | Planned |
| 9 | AWS deployment (EKS, RDS, ElastiCache, S3, Secrets Manager) | Planned |
| 10 | Domain, Route 53 (public/private zones), ACM/TLS | Planned |
| 11 | Hardening: WAF, backups, cost controls, teardown | Planned |

---

## Troubleshooting

| Symptom | Cause and fix |
|---|---|
| `docker compose up` fails binding port 8080 ("access permissions") | Something already holds it. On Windows an old `netsh interface portproxy` rule can; check `netsh interface portproxy show all`. Set `EDGE_PORT` in `.env` to another port (the repo uses 8088) |
| Compose says `no such service: prometheus` | The monitoring overlay is not in the loaded file list. Use the three `-f` flags or set `COMPOSE_FILE` in `.env`. An undefined PowerShell splat variable silently expands to nothing |
| Services start in `Development` mode unexpectedly | A shell-level `ASPNETCORE_ENVIRONMENT` overrides `.env`. Clear it: `Remove-Item Env:ASPNETCORE_ENVIRONMENT` |
| Shop is empty after a fresh start | Expected in Production mode: demo data is Development-only (see [Demo data](#4-demo-data)) |
| `password authentication failed` | The `postgres-credentials` one-shot job reconciles service-role passwords on Compose startup without recreating the volume. If `POSTGRES_PASSWORD` changed for an existing volume, update the PostgreSQL `postgres` role using its current password before changing the `.env` value. |
| `PendingModelChangesWarning` from a migration job | The EF model and the migration snapshot disagree (for example, seed data edited in one place only). Make them identical and add a migration if the model really changed |
| Parallel build fails with `Could not find file ... .nuget/packages` | Shared NuGet cache race; the Dockerfile uses `sharing=locked` to prevent it |
| A container is `unhealthy` but works | The healthcheck tool may be missing from the image (Loki and Tempo are distroless; they have no container healthcheck by design) |
| Browser shows an old page after a deployment | Hard-refresh. HTML is `no-cache`, but a browser that cached an older build keeps it until revalidated |
| Tempo search is empty right after generating traffic | A new trace becomes searchable after roughly 30 seconds. Look it up by trace ID for an immediate answer (see [Traces](#traces-tempo--opentelemetry)), and set the Grafana time range to the last 15 minutes |
| One service never appears in Tempo | It is not exporting. Check `docker compose exec <service> printenv OTEL_EXPORTER_OTLP_ENDPOINT` (expect `http://tempo:4318`) and that the image was rebuilt (`ls /app` contains `OpenTelemetry.Exporter.OpenTelemetryProtocol.dll`). Also check `tempo_distributor_spans_received_total` |
| `Cannot load library libgssapi_krb5.so.2` in migration output | Harmless Npgsql/Kerberos probe; migrations still succeed |
| PowerShell: script "is not digitally signed" | `Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass` |

---

## Contributing and conventions

- Work on a feature branch and open a pull request; commit messages follow [Conventional Commits](https://www.conventionalcommits.org/) (`feat:`, `fix:`, `docs:`, `chore:`).
- Line endings are LF everywhere (`.gitattributes`). Do not reformat files you are not changing.
- Run `docker compose config --quiet` after editing compose files.
- A [gitleaks](https://github.com/gitleaks/gitleaks) pre-commit hook is configured (`.pre-commit-config.yaml`). Never commit `.env` or real credentials.

---

## License

This project is intended for educational and portfolio purposes.
