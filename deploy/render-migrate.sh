#!/bin/sh
# Render: apply database migrations (render.yaml "preDeployCommand"). Runs before each new version
# starts; if it fails, the deploy stops and the old version keeps running.
# The same idempotent script as the "migrate" container: already-applied migrations are skipped, and
# ON_ERROR_STOP makes the first error abort the whole (transactional) script.
set -eu
export PGPASSWORD="$DB_PASSWORD"
exec psql -h "$DB_HOST" -p "$DB_PORT" -U "$DB_USER" -d "$DB_NAME" -v ON_ERROR_STOP=1 -f /app/migrate.sql
