#!/bin/sh
# Render: start the API (the "render" image's command). See render.yaml and docs/deployment-render.md.
#
# 1. Render gives the database as separate values (DB_HOST, DB_PORT, …); the API wants one
#    Npgsql connection string. Render-generated passwords are letters and digits, so no escaping.
# 2. The persistent disk (DATA_DIR) is mounted owned by root: create the folders for product images
#    and sign-in keys and hand them to the app user.
# 3. Run the API as the non-root app user (APP_UID, from the .NET base image), never as root.
set -eu

export ConnectionStrings__Default="Host=${DB_HOST};Port=${DB_PORT};Database=${DB_NAME};Username=${DB_USER};Password=${DB_PASSWORD}"

DATA_DIR="${DATA_DIR:-/var/data}"
mkdir -p "$DATA_DIR/files" "$DATA_DIR/keys"
chown -R "$APP_UID:$APP_UID" "$DATA_DIR"
export Storage__LocalPath="$DATA_DIR/files"
export DataProtection__KeysPath="$DATA_DIR/keys"

exec setpriv --reuid="$APP_UID" --regid="$APP_UID" --clear-groups dotnet /app/FieldOps.Api.dll
