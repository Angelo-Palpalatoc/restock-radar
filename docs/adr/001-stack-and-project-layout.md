# ADR 001: Stack & Lean .NET 8 Solution Layout

- **Status:** Accepted
- **Date:** 2026-12-01

## Context
We need a maintainable full-stack e-commerce operations console using React on the frontend and ASP.NET Core 8 on the backend, testable end-to-end and easy for a reviewer to inspect in under 5 minutes.

## Decision
- **Backend:** ASP.NET Core 8 Web API organized into three projects:
  1. `src/RestockRadar.Domain` — Pure C# domain models and calculators (zero external packages).
  2. `src/RestockRadar.Infrastructure` — EF Core 8 (Npgsql) for Postgres, official `MongoDB.Driver` for MongoDB, seeders, and concrete repository/service implementations.
  3. `src/RestockRadar.Api` — HTTP endpoints, validation, ProblemDetails error handling, Serilog structured logging, OpenAPI/Swagger, and `/health` probes.
- **Tests:**
  1. `tests/RestockRadar.Domain.Tests` — Fast, zero-IO xUnit TDD suite.
  2. `tests/RestockRadar.Api.IntegrationTests` — `WebApplicationFactory` + Testcontainers (`PostgreSql` + `MongoDb`).
- **Frontend:** `web/` — React 19 + TypeScript + Vite + Vitest + Testing Library, styled with clean custom CSS tokens (no heavy UI component framework bloat).

## Consequences
- Fast builds and immediately navigable codebase.
- Pure domain logic remains completely decoupled from database drivers and HTTP concerns.
