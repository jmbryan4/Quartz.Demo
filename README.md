# Quartz.Demo

A .NET 10 rewrite of the 2020 Quartz scheduler demo. It uses Quartz.NET 4.9.0, a PostgreSQL persistent store, the official dashboard, Dapper for job side effects, and OpenTelemetry.

The scheduler packages are Quartz 4.9.0. `Quartz.Dashboard` is pinned to 4.8.1 because `Quartz.HttpClient` 4.9.0 was not on NuGet when this rewrite was done (the 4.9.0 dashboard package depends on it).

The 2020 `netcoreapp3.1` snapshot is on the `legacy/netcoreapp3.1` branch.

## Run locally

```bash
docker compose up --build
```

The API listens on `http://localhost:5080`. The dashboard is at `/quartz` (open in Development). `GET /health` reports process health.

Set `OTEL_EXPORTER_OTLP_ENDPOINT` if you want traces and metrics exported to a collector.

## Tests

```bash
dotnet test Quartz.Demo.slnx -c Release
```

Tests start their own PostgreSQL container with Testcontainers. Docker must be available.

## HTTP API

- `POST /jobs/fire-and-forget` `{ "id": "..." }`
- `POST /jobs/delayed?delaySeconds=2` `{ "id": "..." }`
- `PUT /jobs/recurring` `{ "name": "heartbeat", "intervalSeconds": 2 }` or `{ "name": "nightly", "cron": "0 0 2 * * ?" }`
- `POST /jobs/retry` `{ "id": "..." }` (fails twice, succeeds on the third attempt)
- `POST /jobs/exclusive` `{ "id": "..." }`
- `POST /jobs/continuation` `{ "parentId": "...", "childId": "..." }` (use a parent id containing `fail` to show OnSuccess not releasing the child)
