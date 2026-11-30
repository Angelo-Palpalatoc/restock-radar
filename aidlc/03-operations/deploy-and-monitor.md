# AI-DLC Operations — Deploy, Health & Monitoring

## Production Topology (Low-Cost / Free-Tier Compatible)
- **Frontend (`web/`):** Deploy to **Vercel** (`Root Directory: web`, `Build Command: npm run build`, `Output Directory: dist`). Set `VITE_API_BASE_URL` to the deployed API origin.
- **API (`src/RestockRadar.Api/Dockerfile`):** Deploy container to **Render**, **Fly.io**, or **Azure Container Apps**.
- **PostgreSQL:** **Supabase** (transaction/session pooler connection string in `ConnectionStrings__Postgres`).
- **MongoDB:** **MongoDB Atlas** free M0 cluster (`Mongo__ConnectionString` and `Mongo__DatabaseName`).

## Required Environment Variables (API)
- `ConnectionStrings__Postgres` — Npgsql connection string (`Host=...;Port=5432;Database=...;Username=...;Password=...;SSL Mode=Require`)
- `Mongo__ConnectionString` — MongoDB URI (Atlas SRV or local)
- `Mongo__DatabaseName` — defaults to `restock_radar`
- `Cors__AllowedOrigins` — comma-separated frontend origins (e.g., `https://restock-radar.vercel.app`)
- `AutoMigrateAndSeed` — `true` for demo environments; set `false` in production and run `dotnet ef database update` in CI/CD before traffic cutover.

## Observability & Health Probes
- `GET /health/live` — lightweight liveness probe (`200 OK` when process responds).
- `GET /health` — readiness probe verifying live connectivity and latency to both **PostgreSQL** and **MongoDB**.
- Structured request/application logs emitted via **Serilog** (`UseSerilogRequestLogging`).
- OpenAPI documentation exposed at `/swagger` for contract inspection and client generation.

## Operational Guardrails
- Never commit `.env` files, database credentials, or LLM keys.
- On free-tier container hosts (e.g., Render free tier), configure a 10-minute external uptime ping against `/health/live` or document cold-start latency (~30s) in the README.
