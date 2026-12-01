# Quartz.Demo

.NET 10 demo of Quartz.NET 4.9 with a PostgreSQL job store, official dashboard, and OpenTelemetry.

- Jobs write side effects to `demo_job_runs` through Dapper (`Quartz.Demo.Jobs`).
- The host is a Minimal API plus a hosted Quartz server (`Quartz.Demo.App`).
- Feature proofs live in `tests/Quartz.Demo.Tests` and use Testcontainers PostgreSQL.
- Do not add Hangfire Pro or other paid packages. Do not weaken tests.
