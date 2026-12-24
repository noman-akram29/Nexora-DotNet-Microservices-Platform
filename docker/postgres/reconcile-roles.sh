#!/usr/bin/env bash
set -Eeuo pipefail

: "${AUTH_DB_PASSWORD:?AUTH_DB_PASSWORD is required}"
: "${CUSTOMER_DB_PASSWORD:?CUSTOMER_DB_PASSWORD is required}"
: "${ORDER_DB_PASSWORD:?ORDER_DB_PASSWORD is required}"
: "${PAYMENT_DB_PASSWORD:?PAYMENT_DB_PASSWORD is required}"
: "${PRODUCT_DB_PASSWORD:?PRODUCT_DB_PASSWORD is required}"
: "${REPORT_DB_PASSWORD:?REPORT_DB_PASSWORD is required}"
: "${POSTGRES_PASSWORD:?POSTGRES_PASSWORD is required}"

export PGPASSWORD="$POSTGRES_PASSWORD"

psql \
  --no-psqlrc \
  --set=ON_ERROR_STOP=1 \
  --host=postgres \
  --username=postgres \
  --dbname=postgres <<'SQL'
\getenv auth_password AUTH_DB_PASSWORD
\getenv customer_password CUSTOMER_DB_PASSWORD
\getenv order_password ORDER_DB_PASSWORD
\getenv payment_password PAYMENT_DB_PASSWORD
\getenv product_password PRODUCT_DB_PASSWORD
\getenv report_password REPORT_DB_PASSWORD

SELECT format('CREATE ROLE %I LOGIN PASSWORD %L', 'auth_service', :'auth_password')
WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'auth_service') \gexec
SELECT format('ALTER ROLE %I WITH LOGIN PASSWORD %L', 'auth_service', :'auth_password') \gexec
SELECT format('CREATE DATABASE %I OWNER %I', 'auth_db', 'auth_service')
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'auth_db') \gexec

SELECT format('CREATE ROLE %I LOGIN PASSWORD %L', 'customer_service', :'customer_password')
WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'customer_service') \gexec
SELECT format('ALTER ROLE %I WITH LOGIN PASSWORD %L', 'customer_service', :'customer_password') \gexec
SELECT format('CREATE DATABASE %I OWNER %I', 'customer_db', 'customer_service')
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'customer_db') \gexec

SELECT format('CREATE ROLE %I LOGIN PASSWORD %L', 'order_service', :'order_password')
WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'order_service') \gexec
SELECT format('ALTER ROLE %I WITH LOGIN PASSWORD %L', 'order_service', :'order_password') \gexec
SELECT format('CREATE DATABASE %I OWNER %I', 'order_db', 'order_service')
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'order_db') \gexec

SELECT format('CREATE ROLE %I LOGIN PASSWORD %L', 'payment_service', :'payment_password')
WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'payment_service') \gexec
SELECT format('ALTER ROLE %I WITH LOGIN PASSWORD %L', 'payment_service', :'payment_password') \gexec
SELECT format('CREATE DATABASE %I OWNER %I', 'payment_db', 'payment_service')
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'payment_db') \gexec

SELECT format('CREATE ROLE %I LOGIN PASSWORD %L', 'product_service', :'product_password')
WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'product_service') \gexec
SELECT format('ALTER ROLE %I WITH LOGIN PASSWORD %L', 'product_service', :'product_password') \gexec
SELECT format('CREATE DATABASE %I OWNER %I', 'product_db', 'product_service')
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'product_db') \gexec

SELECT format('CREATE ROLE %I LOGIN PASSWORD %L', 'report_service', :'report_password')
WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'report_service') \gexec
SELECT format('ALTER ROLE %I WITH LOGIN PASSWORD %L', 'report_service', :'report_password') \gexec
SELECT format('CREATE DATABASE %I OWNER %I', 'report_db', 'report_service')
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'report_db') \gexec
SQL
