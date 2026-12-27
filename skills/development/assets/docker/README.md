# Local middleware with Docker Desktop: EMQX and TimescaleDB

This example is for projects that need both services. Use this directory in a trusted, isolated development checkout with simulated devices only. Backend, Edge and Unity build and publish separately. No real PLC is involved.

| Service | Default host endpoint | Purpose |
|---|---|---|
| `mqtt` | `127.0.0.1:1883` | EMQX for simulated Backend and Edge traffic |
| `mqtt` dashboard | `http://127.0.0.1:18083` | Inspect clients and subscriptions; sign in as `admin` with the initial dashboard password |
| `db` | `127.0.0.1:5432` | PostgreSQL 17, database `twin`, with TimescaleDB for optional history |

The dashboard password **does not protect MQTT**. This sample allows anonymous local MQTT clients. Never use it on a shared host, connect real equipment, expose ports to the LAN or bridge to a site broker. For multi-user use, require authenticated clients, TLS and topic ACLs first.

## First start

1. Copy this directory including `.env.example` to `docker/` beside `src/`. Add `/docker/.env` to the project's `.gitignore`. Start Docker Desktop with Linux containers and Docker Compose v2 supporting `--wait`. The first pull needs registry access or preloaded images for your CPU.
2. From the project root, `cd docker`. Create `.env` **once** with `cp .env.example .env` (PowerShell: `Copy-Item .env.example .env`). Choose a unique stable `COMPOSE_PROJECT_NAME` per checkout and distinct random passwords for the dashboard, database administrator and Backend runtime role. Change conflicting host ports here. Never commit `.env` or share rendered configuration.
3. Run the following commands from `docker/`:

```sh
docker compose config --quiet
docker compose up -d --wait
docker compose ps
docker compose exec db psql -U postgres -d twin -c "SELECT rolname, rolsuper FROM pg_roles WHERE rolname = 'twin_backend';"
docker compose exec db psql -U postgres -d twin -c "SELECT extversion FROM pg_extension WHERE extname = 'timescaledb';"
```

Expect two healthy services, `twin_backend` with `rolsuper` false and one extension version. Open the dashboard and follow any password-change prompt. Use the host endpoints above in local application settings, not `mqtt` or `db` (Compose network names). Fresh initialization creates `twin_backend` with `POSTGRES_BACKEND_PASSWORD`. Keep `postgres` for administration. Run Backend migrations separately under an authorized migration identity and grant the runtime role only required object access. Edge needs no database credentials. Health checks do not prove message delivery: verify a fictional observation through the simulator, with control disabled.

## Daily operation

After creation, Docker Desktop shows the group under the project name. Expand it to view individual logs or stop/start the group. Use Compose to apply changes.

| Task | Command from `docker/` |
|---|---|
| Start or apply updated settings | `docker compose up -d --wait` |
| Inspect status including stopped containers | `docker compose ps -a` |
| Inspect recent logs | `docker compose logs --timestamps --tail=100 mqtt db` |
| Stop without removing containers | `docker compose stop` |
| Resume stopped containers | `docker compose start` |
| Restart just the broker without reloading Compose settings | `docker compose restart mqtt` |
| Remove containers and network, keep named volumes | `docker compose down` |

Stop simulated clients first. Services use `unless-stopped`; explicitly stopped services stay stopped. `pg-data` holds the database and `mqtt-data` holds broker state, not a telemetry archive. **Do not use `down -v` for routine cleanup:** it deletes the named volumes. Volumes are not backups.

## If something fails

- **Port in use:** change only the conflicting port in `.env`, reapply settings and update the host client. Do not stop an unrelated service.
- **Missing history or old password:** check project name and volumes first. Changing the name selects different volumes. Database initialization scripts and initial credentials do not reapply to existing data. Use explicit migrations and account management, not a volume reset.
- **Unhealthy or missing image:** inspect the service logs, image tag and platform support. Redact credentials before sharing evidence. Do not switch PostgreSQL major versions on an existing volume without a tested migration.

Keep service configuration in its own subdirectory under this single Compose stack. Add extra management tools only on explicit request. Provision databases, accounts and extensions here; Backend migrations own business tables, indexes and hypertables. Never add Docker startup to the application release pipeline.
