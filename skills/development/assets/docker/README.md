# Local infrastructure: EMQX and TimescaleDB

This example supports one simulated read-only twin (D01). Backend, Edge and Unity run and publish independently. Use an isolated host only. These example listeners are plaintext: choose loopback explicitly. Do not expose them to a site network without approved TLS, source restrictions and access controls. Never connect this example to production or real equipment.

## Before starting anything

1. Use Docker Desktop or Docker Engine with Compose v2 supporting `--wait` and `bind.create_host_path: false`. Confirm the pinned images are approved and tested on the target CPU and OS. Run commands from the target project's `docker/`, not the installed skill. Ignore `/docker/.env` in Git. Copy `.env.example` to `.env` once on each host, restrict read access and fill it locally. Do not share `.env`, full Compose output, inspection dumps or screenshots of credentials. Check for shell overrides.
2. Choose a unique `COMPOSE_PROJECT_NAME` in `project-environment-instance` form, e.g. `crane-dev-01`. Compose names containers and networks. **Names do not isolate host paths or ports.** Set `DATA_ROOT` to an absolute directory on the Docker host, outside source and release folders. Pre-provision separate `mqtt` and `postgresql` subdirectories, or set absolute `MQTT_DATA_DIR` and `POSTGRES_DATA_DIR` overrides. Never share writable paths between instances.
3. Verify the intended disk is mounted, paths exist, directory ownership and permissions suit the image users, Docker can access the paths and free space is adequate. **Stop before startup on any mismatch.** Bind mounts prohibit automatic directory creation, but an existing directory cannot prove the correct disk is mounted. Arrange host boot ordering so storage is available before Docker restarts containers. Preserve existing named volumes; never switch an existing project to empty directories as an upgrade.
4. Set each host IP explicitly. Change conflicting ports in `.env` and update clients, never silently reassign. Use distinct random passwords for all accounts. Check host clocks against the approved time source. Containers use UTC; display in site time only.

| Endpoint | Host address variable | Default port | Use |
|---|---|---|---|
| MQTT | `MQTT_BIND_IP` | 1883 | D01 simulated telemetry |
| EMQX dashboard | `EMQX_DASHBOARD_BIND_IP` | 18083 | Administrator only |
| PostgreSQL | `POSTGRES_BIND_IP` | 5432 | Backend business data and time-series history |

## Start and provision

```sh
docker compose config --quiet
docker compose config --services
docker compose up -d --wait
docker compose ps
```

Expect `mqtt` and `db` to start independently and become healthy. Configuration validation does not verify mounts, credentials or delivery. Use the configured host addresses and ports in host applications, not the Compose service names.

**Broker:** Sign in at the configured dashboard endpoint as `admin` with `EMQX_DASHBOARD_PASSWORD` on first use. Follow any password-change prompt and update the protected record. Verify the password authenticator is enabled and the mounted ACL is the only authorization source. In Authentication → Built-in Database, create these **non-superuser** accounts before starting clients:

| Username | Local password entry | Only allowed operation |
|---|---|---|
| `backend` | `MQTT_BACKEND_PASSWORD` | Subscribe to `e2b/v1/telemetry/D01` |
| `edge-D01` | `MQTT_EDGE_D01_PASSWORD` | Publish to `e2b/v1/telemetry/D01` |

Client passwords in `.env` are operator inputs, not automatically imported or passed to the broker container. Give each client only its own credential and a unique client ID. For every extra Edge add a separate account, password entry and exact device rules in `mqtt/config/acl.conf`. No anonymous access or command topics. In isolation verify anonymous and wrong-password connections fail, cross-device access is denied and only the intended simulated observation arrives. If any check fails, keep clients disconnected. The dashboard password alone is not MQTT authentication.

**Database:** On first initialization verify a non-superuser runtime role and one extension version:

```sh
docker compose exec db psql -U postgres -d twin -c "SELECT rolname, rolsuper FROM pg_roles WHERE rolname = 'twin_backend';"
docker compose exec db psql -U postgres -d twin -c "SELECT extversion FROM pg_extension WHERE extname = 'timescaledb';"
```

Use `postgres` for administration only. Backend migrations run separately under an authorized migration identity and grant `twin_backend` only required object access. Edge gets no database credentials. Changing `.env` does not rotate persisted accounts or rerun initialization. If history appears missing, check the actual mount and project identity first; do not reset data.

## Daily operation

Docker Desktop shows the project group after creation. Stop simulated clients first when taking services down.

| Task | Command |
|---|---|
| Apply settings after preflight | `docker compose up -d --wait` |
| Inspect status, including stopped containers | `docker compose ps -a` |
| Inspect recent logs; redact before sharing | `docker compose logs --timestamps --tail=100 mqtt db` |
| Stop without removing containers | `docker compose stop` |
| Resume unchanged containers after checking storage | `docker compose start` |
| Remove containers and network, keep host data | `docker compose down` |

`unless-stopped` recovers exited containers but respects manual stops. An unhealthy running process is not automatically restarted. Preserve status, timestamps and logs for diagnosis before intervention. Docker rotates stdout/stderr at 10 MB per file, five files per container; tune `*_LOG_SIZE` and `*_LOG_FILES` independently. Application files and audit retention are separate.

## Manual database backup and recovery rehearsal

Use approved isolated data and a protected backup destination outside the live data tree and Git. Replace `ABSOLUTE_BACKUP_FILE` below with a quoted absolute host path and a new filename per backup. Capture role definitions, grants, image and extension versions and migration revision separately. Coordinate a consistent backup window. This example avoids binary shell redirection:

```sh
docker compose exec -T db pg_dump -U postgres -d twin -Fc -f /tmp/twin.dump
docker compose exec -T db pg_restore --list /tmp/twin.dump
docker compose cp db:/tmp/twin.dump "ABSOLUTE_BACKUP_FILE"
```

Protect, checksum and verify the copy; remove temporary copies according to site policy. Listing the archive is not a restore test.

On a **separate disposable project** with new paths, ports, compatible versions and required roles, copy the verified archive into the recovery container. Never restore over the source. Use a fresh database and stop at the first error:

```sh
docker compose cp "ABSOLUTE_BACKUP_FILE" db:/tmp/twin.dump
docker compose exec -T db createdb -U postgres twin_check
docker compose exec -T db psql -U postgres -d twin_check -v ON_ERROR_STOP=1 -c "CREATE EXTENSION IF NOT EXISTS timescaledb;"
docker compose exec -T db psql -U postgres -d twin_check -v ON_ERROR_STOP=1 -c "SELECT timescaledb_pre_restore();"
docker compose exec -T db pg_restore -U postgres --exit-on-error -d twin_check /tmp/twin.dump
docker compose exec -T db psql -U postgres -d twin_check -v ON_ERROR_STOP=1 -c "SELECT timescaledb_post_restore();"
```

Confirm schema revision, grants, sample counts and a known time range before accepting recovery. Keep failed rehearsals isolated. Database dumps do not include broker state. Schedule backups only on request after confirming destination, retention, frequency and recovery owner.
