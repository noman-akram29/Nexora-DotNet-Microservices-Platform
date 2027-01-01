# Nexora Docker Hub CI/CD deployment runbook

## Scope and safety

- Docker Hub namespace: `nomanakram29`.
- Images are Linux/amd64 and are published with both the Azure build ID and source-commit tags.
- The signed image manifest records immutable registry digests. CD verifies the RSA signature and deploys by digest.
- CI, Linux CD, and Windows CD are all manual-only (`trigger: none`, `pr: none`).
- CD contains an explicit Manual Validation gate. It does not run until a user approves.
- No pipeline has been queued as part of this repository change. No images have been pushed and no containers have been deployed or restarted.
- Do not use `docker-compose.override.yml` for deployments. It is a local-development override.

## Azure DevOps setup required before running pipelines

1. Create a **Docker Registry** service connection named `DockerHub-Nexora`, targeting Docker Hub and authenticated as `nomanakram29` with a Docker Hub access token. Do not store credentials in Git.
2. Add the existing RSA-3072 manifest signing private key to Azure DevOps Secure Files under the secure-file ID already referenced by the pipeline. Its public-key SHA-256 fingerprint must remain:
   `4CC3A8A0172268993323745F6D510AA095FC1A76814B100FDC5B54FE2E0E59E8`.
   Authorize the Docker CI pipeline to use that secure file.
3. Create an Azure DevOps YAML pipeline named **Nexora-Docker-CI** from `/azure-pipelines-docker-ci.yml` on branch `docker-deployment`.
4. Create the Windows CD pipeline from `/azure-pipelines-cd-docker-windows.yml` and the Linux CD pipeline from `/azure-pipelines-cd-docker-linux.yml`. The pipeline resource in both CD files expects the CI pipeline name **Nexora-Docker-CI**.
5. Create Azure DevOps environments:
   - `Nexora-Docker-Windows-Deployment`
   - `Nexora-Docker-Linux-Deployment`
   Configure environment approvals/checks and permissions to restrict who can deploy. The YAML also includes a Manual Validation approval job.
6. Ensure each self-hosted agent is online in its dedicated pool:
   - Windows: `Nexora-Docker-Windows` (Docker Desktop context `desktop-linux`)
   - Linux: `Nexora-Docker-Linux` (Ubuntu native Docker context `default`)

## Host-side environment files

Create these files locally on their respective targets; never commit them:

- Windows Docker Desktop: `C:\ProgramData\Nexora\Docker\.env`
- Ubuntu native Docker Engine: `/etc/nexora/docker.env`

Use `.env.example` as the variable-name reference and supply unique, strong secrets for the target environment. Do not copy production secrets into this repository or pipeline YAML. The CD jobs only check that the relevant file exists; Compose reads it for service configuration. On Windows, ensure Docker Desktop can access the configured Windows log folders used by the Windows monitoring overlay.

## CI pipeline

Queue `Nexora-Docker-CI` manually. It:
1. Restores, builds, and tests the .NET solution.
2. Validates the trusted manifest signing key before any image push.
3. Builds and pushes 11 images to Docker Hub:
   - `nexora-authservice`
   - `nexora-customerservice`
   - `nexora-orderservice`
   - `nexora-paymentservice`
   - `nexora-productservice`
   - `nexora-reportservice`
   - `nexora-notificationservice`
   - `nexora-aggregatorservice`
   - `nexora-apigateway`
   - `nexora-migrations`
   - `nexora-frontend`
4. Publishes the signed `Nexora-Docker-Images` pipeline artifact.

## CD pipelines

Queue only the intended platform pipeline manually. Optionally supply `expectedBuildId` to pin the deployment to a particular successful CI run. Blank selects the latest successful CI artifact associated with the configured pipeline resource.

Before any Compose operation, the job verifies the manifest schema, trusted public-key fingerprint, detached signature, namespace, complete 11-image set, and digest syntax. It also verifies the Docker context and engine identity to prevent cross-target deployment.

- Windows command stack: `docker-compose.yml` + `docker-compose.deploy.yml` + `docker-compose.monitoring.yml` + `docker-compose.monitoring.windows.yml`.
- Linux command stack: `docker-compose.yml` + `docker-compose.deploy.yml` + `docker-compose.monitoring.yml` + `docker-compose.monitoring.linux.yml`.

The deployment overlay clears all image build contexts and replaces local tags with signed digest references. Windows monitoring mounts Windows application, IIS W3C, and FREB logs. Linux monitoring mounts only the native Docker socket and uses a Linux-only Prometheus configuration; it does not mount Windows/IIS paths.

After approval, CD validates Compose, pulls the verified images, and runs `docker compose up`. This is the actual deployment operation; do not approve until the correct host, environment file, and release have been reviewed.

## Important limitations / follow-up

- The two Docker engines are isolated but share the same physical Windows host, CPU, memory, disk, and power. They are separate test/deployment targets, not independent production failure domains.
- The Linux monitoring overlay currently collects container logs and application metrics only. Linux host metrics/exporters can be added separately after the base deployment is validated.
- Docker Hub repositories must be writable by the configured account. Keep the namespace and repository names consistent with the pipeline.
- No deployment is authorized by this runbook itself; each CD execution requires an explicit manual queue and approval.
