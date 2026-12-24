# ---------------------------------------------------------------- build stage
FROM node:24.23.0-alpine AS build
WORKDIR /app

# Layer 1: dependency manifests only -> the slow "npm ci" layer is reused until package*.json changes.
COPY package*.json ./
RUN npm ci

COPY . .
RUN npm run build

# -------------------------------------------------------------- runtime stage
FROM node:24.23.0-alpine AS runtime
ENV NODE_ENV=production
ENV PORT=4000
WORKDIR /app

COPY package*.json ./
RUN npm ci --omit=dev && npm cache clean --force

COPY --from=build /app/dist/nexora-shop ./dist/nexora-shop

# Run as the unprivileged "node" user that ships with the image (files stay root-owned = read-only for the app).
USER node
EXPOSE 4000

CMD ["node", "dist/nexora-shop/server/server.mjs"]
