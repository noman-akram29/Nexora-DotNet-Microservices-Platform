# Nexora Shop – Angular 18 Frontend

Clean, production-ready Angular 18 foundation for the **Nexora DotNet Microservices Platform**.

## Stack

- Angular 18 (Standalone + SSR)
- NgRx (Store + Effects)
- NG-ZORRO (Ant Design)
- TypeScript strict mode

## Features Included

- JWT Authentication (Login / Register / OTP Verify / Password Reset / Refresh / Logout)
- Auth Interceptor + Token Refresh
- Global Loading Indicator
- Product Catalog (search + pagination)
- Product Detail page
- Clean layout with header
- Proper error handling and loading states

## Prerequisites

- Node.js 20+
- Backend running (API Gateway at `http://localhost:5000`)

## Setup

```bash
cd nexora-frontend
npm install
npm start
```

App runs at: **http://localhost:4200**

## Environment

API base URL is configured in:

- `src/environments/environment.ts` → `http://localhost:5000/api/v1`

## Project Structure

```
src/app/
├── core/               # Services, interceptors, guards, models
├── features/
│   ├── auth/           # Login, Register, Verify, Forgot Password
│   └── products/       # Product List + Detail
├── layout/             # Header + Main Layout
├── store/              # NgRx (auth + products)
└── shared/
```

## Next Steps (you can expand)

- Shopping cart + checkout
- Admin panel (products, orders, users, roles)
- Customer profile
- Reports dashboard

## Notes

- Do **not** modify the existing backend.
- All requests go through the API Gateway (`localhost:5000`).
- Refresh token uses HttpOnly cookie (`withCredentials: true`).
- Access token is stored in `localStorage` for simplicity.
