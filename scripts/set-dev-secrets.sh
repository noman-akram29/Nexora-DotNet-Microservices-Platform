#!/usr/bin/env bash
# Sets .NET user-secrets for every service, reading values from the repo-root .env
# (single source of truth shared with docker compose).
# Usage (from anywhere): ./scripts/set-dev-secrets.sh [path/to/.env]
set -euo pipefail
cd "$(dirname "$0")/.."
ENV_FILE="${1:-.env}"
[[ -f "$ENV_FILE" ]] || { echo "$ENV_FILE not found. Copy .env.example to .env and set real values first." >&2; exit 1; }

# Load KEY=VALUE pairs into E_KEY variables (no shell expansion of values).
while IFS='=' read -r k v; do
  v="${v//$'\r'/}"
  k="${k//[^A-Za-z0-9_#]/}"            # keep only identifier chars: drops BOM, CR, spaces
  [[ -z "$k" || "$k" == \#* ]] && continue
  v="${v%\"}"; v="${v#\"}"
  printf -v "E_${k}" '%s' "$v"
done < <(LC_ALL=C sed '1s/^\xEF\xBB\xBF//' "$ENV_FILE" | tr -d '\r')

REQUIRED=(AUTH_DB_PASSWORD CUSTOMER_DB_PASSWORD ORDER_DB_PASSWORD PAYMENT_DB_PASSWORD PRODUCT_DB_PASSWORD REPORT_DB_PASSWORD
  JWT_SECRET_KEY JWT_REFRESH_SECRET_KEY JWT_ISSUER JWT_AUDIENCE REDIS_PASSWORD RABBITMQ_DEFAULT_USER RABBITMQ_DEFAULT_PASS
  MINIO_ROOT_USER MINIO_ROOT_PASSWORD MINIO_BUCKET_NAME SMTP_HOST SMTP_PORT SMTP_SECURITY SMTP_FROM_EMAIL SMTP_FROM_NAME
  NEXORA_ADMIN_EMAIL NEXORA_ADMIN_PASSWORD)
for k in "${REQUIRED[@]}"; do
  n="E_$k"; [[ -n "${!n:-}" ]] || { echo "Missing or empty $k in $ENV_FILE" >&2; exit 1; }
done
need() { local n="E_$1"; printf '%s' "${!n}"; }   # safe: all keys were validated above
set_s() { dotnet user-secrets set "$2" "$3" --project "$1" >/dev/null; printf '  %-20s %s\n' "$1" "$2"; }

JWT_SERVICES=(AuthService ApiGateway CustomerService OrderService PaymentService ProductService ReportService AggregatorService)
REDIS_SERVICES=(AuthService CustomerService OrderService PaymentService ProductService ReportService AggregatorService)
RABBIT_SERVICES=(AuthService CustomerService NotificationService OrderService PaymentService ProductService ReportService)
ALL_SERVICES=(AuthService ApiGateway CustomerService NotificationService OrderService PaymentService ProductService ReportService AggregatorService)

for p in "${ALL_SERVICES[@]}"; do dotnet user-secrets init --project "$p" >/dev/null; done

db() { echo "Host=localhost;Port=5555;Database=$1_db;Username=$1_service;Password=$2"; }

for p in "${JWT_SERVICES[@]}"; do
  set_s "$p" Jwt:SecretKey "$(need JWT_SECRET_KEY)"
  set_s "$p" Jwt:Issuer    "$(need JWT_ISSUER)"
  set_s "$p" Jwt:Audience  "$(need JWT_AUDIENCE)"
done
for p in "${REDIS_SERVICES[@]}"; do
  set_s "$p" ConnectionStrings:Redis "localhost:6379,password=$(need REDIS_PASSWORD)"
done
for p in "${RABBIT_SERVICES[@]}"; do
  set_s "$p" RabbitMQ:Host localhost
  set_s "$p" RabbitMQ:Port 5600
  set_s "$p" RabbitMQ:Username "$(need RABBITMQ_DEFAULT_USER)"
  set_s "$p" RabbitMQ:Password "$(need RABBITMQ_DEFAULT_PASS)"
done

set_s AuthService ConnectionStrings:AuthDb "$(db auth "$(need AUTH_DB_PASSWORD)")"
set_s AuthService Jwt:RefreshSecretKey "$(need JWT_REFRESH_SECRET_KEY)"
set_s AuthService NEXORA_ADMIN_EMAIL "$(need NEXORA_ADMIN_EMAIL)"
set_s AuthService NEXORA_ADMIN_PASSWORD "$(need NEXORA_ADMIN_PASSWORD)"

set_s CustomerService ConnectionStrings:Default "$(db customer "$(need CUSTOMER_DB_PASSWORD)")"
set_s OrderService    ConnectionStrings:Default "$(db order    "$(need ORDER_DB_PASSWORD)")"
set_s PaymentService  ConnectionStrings:Default "$(db payment  "$(need PAYMENT_DB_PASSWORD)")"
set_s ProductService  ConnectionStrings:Default "$(db product  "$(need PRODUCT_DB_PASSWORD)")"
set_s ReportService   ConnectionStrings:Default "$(db report   "$(need REPORT_DB_PASSWORD)")"

# Order calls Product over HTTP; the code's default is the Docker hostname.
set_s OrderService ProductService:BaseUrl http://localhost:5165

for p in ProductService CustomerService; do
  set_s "$p" MinioSettings:Endpoint       localhost:9000
  set_s "$p" MinioSettings:PublicEndpoint localhost:9000
  set_s "$p" MinioSettings:AccessKey      "$(need MINIO_ROOT_USER)"
  set_s "$p" MinioSettings:SecretKey      "$(need MINIO_ROOT_PASSWORD)"
  set_s "$p" MinioSettings:BucketName     "$(need MINIO_BUCKET_NAME)"
  set_s "$p" MinioSettings:UseSSL         false
done

# SMTP: .env uses the Docker hostname "mailpit"; from the host it is localhost:1025.
SMTP_HOST_V="$(need SMTP_HOST)"; SMTP_PORT_V="$(need SMTP_PORT)"
if [[ "$SMTP_HOST_V" == "mailpit" ]]; then SMTP_HOST_V=localhost; SMTP_PORT_V=1025; fi
set_s NotificationService Smtp:Host      "$SMTP_HOST_V"
set_s NotificationService Smtp:Port      "$SMTP_PORT_V"
set_s NotificationService Smtp:Security  "$(need SMTP_SECURITY)"
set_s NotificationService Smtp:FromEmail "$(need SMTP_FROM_EMAIL)"
set_s NotificationService Smtp:FromName  "$(need SMTP_FROM_NAME)"
[[ -n "${E_SMTP_USERNAME:-}" ]] && set_s NotificationService Smtp:Username "$E_SMTP_USERNAME"
[[ -n "${E_SMTP_PASSWORD:-}" ]] && set_s NotificationService Smtp:Password "$E_SMTP_PASSWORD"
echo "Done."