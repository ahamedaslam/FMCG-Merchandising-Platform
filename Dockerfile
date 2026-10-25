# FieldOps container images. Used by docker-compose.yml; see README "Docker".
#
#   runtime  – the API, serving the built React app from wwwroot (one origin, like production)
#   migrate  – a one-off job that applies the EF Core migrations with psql (never at API startup)
#   render   – runtime + psql + migration script, for Render (render.yaml); the default (last) stage

# ── 1. Frontend: typecheck + Vite build → /repo/src/FieldOps.Api/wwwroot ──
FROM node:24-bookworm-slim AS web
WORKDIR /repo/web
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web/ ./
RUN npm run build

# ── 2. Backend: locked restore, Release publish ──
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api
WORKDIR /repo
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/FieldOps.Domain/FieldOps.Domain.csproj src/FieldOps.Domain/packages.lock.json src/FieldOps.Domain/
COPY src/FieldOps.Api/FieldOps.Api.csproj src/FieldOps.Api/packages.lock.json src/FieldOps.Api/
RUN dotnet restore src/FieldOps.Api --locked-mode
COPY src/ src/
RUN dotnet publish src/FieldOps.Api -c Release --no-restore -o /out

# ── 3. Migrations as an idempotent SQL script, generated from the code (so it can't drift) ──
FROM api AS migrations
RUN dotnet tool install --global dotnet-ef --version 10.0.12
# EF builds the app's services to find the DbContext; it needs *a* connection string, not a database.
RUN ConnectionStrings__Default="Host=unused" /root/.dotnet/tools/dotnet-ef migrations script \
        --idempotent --project src/FieldOps.Api --configuration Release --no-build --output /migrate.sql

FROM postgres:17-alpine AS migrate
COPY --from=migrations /migrate.sql /migrate.sql
# Connection comes from PGHOST / PGDATABASE / PGUSER / PGPASSWORD. Safe to run again: already-applied
# migrations are skipped. EF's script wraps itself in a transaction; ON_ERROR_STOP makes the first
# error abort it, so it's all or nothing.
ENTRYPOINT ["psql", "-v", "ON_ERROR_STOP=1", "-f", "/migrate.sql"]

# ── 4. Runtime: ASP.NET Core only (no SDK), non-root user ──
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=api /out ./
COPY --from=web /repo/src/FieldOps.Api/wwwroot ./wwwroot
# Folders for the session-cookie keys (DataProtection:KeysPath) and uploaded files such as product
# images (Storage:LocalPath); a volume is mounted on each.
RUN mkdir /keys /files && chown "$APP_UID" /keys /files
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "FieldOps.Api.dll"]

# ── 5. Render (render.yaml): the runtime image plus psql and the migration script ──
# Last stage on purpose: Render builds the last stage. docker compose picks "runtime"/"migrate" by name.
# Starts as root only to prepare the persistent disk; render-start.sh then runs the API as APP_UID.
FROM runtime AS render
USER root
RUN apt-get update \
    && apt-get install -y --no-install-recommends postgresql-client \
    && rm -rf /var/lib/apt/lists/*
COPY --from=migrations /migrate.sql /app/migrate.sql
COPY deploy/render-start.sh deploy/render-migrate.sh /app/
RUN chmod 755 /app/render-start.sh /app/render-migrate.sh
# CMD, not ENTRYPOINT: Render's pre-deploy command (/app/render-migrate.sh) then replaces it cleanly.
ENTRYPOINT []
CMD ["/app/render-start.sh"]
