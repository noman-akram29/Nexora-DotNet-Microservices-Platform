# Nexora Global Test Suite

The suite has one entry point and one shared unit-test project. The integration/regression adapter changes by deployment environment; the API and frontend assertions are shared for Docker, Kubernetes, and CI deployment targets.

## Test layers

| Layer | Execution | Coverage |
|---|---|---|
| Unit | Every run | .NET service logic, validation, aggregation, token/auth contracts, consumers and shared components in `Nexora.UnitTests` |
| Integration | Against a running deployment | Gateway liveness, API-to-service path through products/categories, product detail, frontend SSR |
| Contract | Integration run | JSON response validity, product envelope/data shape, product ID consistency |
| Regression | Integration run | Public catalog endpoints, anonymous access to protected profile rejected with 401, frontend product route |
| Smoke | Integration run | Gateway and frontend availability |
| SSR/API journey | Integration run | Public frontend product page renders a product returned by the API |

The IIS adapter additionally audits the deployed Ocelot configuration and all configured route authorization policies. The shared test runner retains the existing IIS checks.

## Run on IIS

From repository root:

```powershell
.\tests\Run-Nexora-Tests.ps1 -Environment IIS
```

## Run on Docker Compose

Start the normal Compose stack first. The API Gateway is published at port 5000. The test runner defaults the edge URL to port 8088, matching the checked-in `.env.example`. Compose falls back to port 8080 only when `EDGE_PORT` is unset; pass that URL explicitly in that case.

```powershell
docker compose up -d --build
.\tests\Run-Nexora-Tests.ps1 -Environment Docker
```

Defaults:
- Public base URL: `http://127.0.0.1:8088` (Nginx edge)
- Gateway liveness: `http://127.0.0.1:5000/health/live`

When using another custom edge port:

```powershell
.\tests\Run-Nexora-Tests.ps1 -Environment Docker -BaseUrl "http://127.0.0.1:8090" -GatewayHealthUrl "http://127.0.0.1:5000/health/live"
```

## Run against Kubernetes

Deploy the application first, then supply its reachable Ingress/load-balancer URL. The suite does not create or modify a cluster.

```powershell
.\tests\Run-Nexora-Tests.ps1 -Environment Kubernetes -BaseUrl "https://nexora.example.com" -GatewayHealthUrl "https://nexora.example.com/health/live"
```

If the cluster exposes gateway health on a separate service/port, pass that URL through `-GatewayHealthUrl`. The BaseUrl must route `/api/v1/*` to the gateway and frontend routes to Angular SSR.

## Run after a CI/CD deployment

Run the same command from the pipeline agent after deployment and endpoint availability:

```powershell
.\tests\Run-Nexora-Tests.ps1 -Environment CI -BaseUrl "$(NEXORA_BASE_URL)" -GatewayHealthUrl "$(NEXORA_GATEWAY_HEALTH_URL)"
```

The .NET unit tests can run before deployment on every build. Run the shared integration/regression stages after a test environment is deployed. CI/CD is the runner; IIS, Docker, or Kubernetes is the target environment.

## Options

```powershell
# Unit tests only (does not validate a deployment)
.\tests\Run-Nexora-Tests.ps1 -Environment IIS -SkipIntegration

# Skip frontend checks when the target intentionally has no frontend
.\tests\Run-Nexora-Tests.ps1 -Environment Kubernetes -BaseUrl "https://api.example.com" -SkipFrontend

# IIS only: omit readiness probes while retaining liveness and route/API checks
.\tests\Run-Nexora-Tests.ps1 -Environment IIS -SkipReadiness
```

## Test-account handling and safety

The integration checks are read-only except for the optional authenticated IIS checks already present in the IIS adapter. Anonymous protected-route validation does not submit business mutations. Valid-account forwarding requires `NEXORA_TEST_USERNAME` and `NEXORA_TEST_PASSWORD` to be set securely in the execution environment; never commit credentials or paste them into source control.

A check that cannot run because a required endpoint or test account is absent must be reported as skipped or failed with a reason; it must not be counted as passed. A green IIS run is not evidence that Docker or Kubernetes has been tested: execute the same runner against each target to establish that environment's result.

## Current scope boundaries

The current global adapter validates the shared public API and frontend path. It does not yet perform destructive order/payment workflows, provision infrastructure, run browser-driven UI automation, or inspect Kubernetes cluster objects. Those require isolated test data/accounts and deployment-specific access. Do not run write workflows against production data.
