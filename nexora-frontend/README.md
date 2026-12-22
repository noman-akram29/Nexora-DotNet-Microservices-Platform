# Nexora Shop Frontend

Angular 22 standalone application with server-side rendering, NgRx, and NG-ZORRO.

## Requirements

- Node.js 24.23.x and npm 11 (same versions as the frontend Docker image)
- The API Gateway at `http://localhost:5000` for local development

## Local development

```powershell
Set-Location .\nexora-frontend
npm ci
npm start
```

The Angular dev server runs at `http://localhost:4200`. Development API requests use `http://localhost:5000/api/v1`; production browser requests use the relative `/api/v1` path through the edge proxy.

## Production build and SSR

```powershell
npm run build
npm run serve:ssr:nexora-shop
```

The build produces browser assets and the SSR server under `dist/nexora-shop`. Static prerendering is disabled because pages need live API data. At runtime, the SSR server uses `API_INTERNAL_URL` to reach the gateway; Docker Compose sets it to `http://apigateway:8080`.

The frontend does not currently define a unit-test target. Use `npm run build` to validate the frontend; the repository's .NET unit tests are run separately with `dotnet test MicroserviceShop.slnx` from the repository root.
