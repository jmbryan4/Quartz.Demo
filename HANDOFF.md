# Handoff

## Done
- Rewrote the 2020 `netcoreapp3.1` / Quartz 3.2 demo on .NET 11 and Quartz 4.9.0.
- 2020 snapshot is on `legacy/netcoreapp3.1`.
- Feature matrix tests use Testcontainers PostgreSQL.

## Next
- Written comparison against Hangfire.Demo after both PRs are green (separate step; no benchmark in this pass).

## Failing tests
- None at the time of the last local `dotnet test -c Release` run.
