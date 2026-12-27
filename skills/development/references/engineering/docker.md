# Assemble a project-specific Docker directory

Start with the project's local dependency list, not the example inventory. For existing projects merge only the requested changes and preserve local work. Never copy both template directories into a project. Produce one root `docker/compose.yaml`, `.env.example` and `README.md` plus only the files consumed by selected services.

| Local need | What to take from the example |
|---|---|
| None, unknown or already provided externally | Keep the empty scaffold; no secrets, services, volumes or startup required. Record unknowns rather than guessing. |
| MQTT only | `mqtt`, `mqtt-data`, `MQTT_PORT` and `EMQX_*`. No database variables, SQL, mounts or checks. |
| PostgreSQL with time-series history only | `db`, `pg-data`, `POSTGRES_*` and `postgresql/init/`. No broker settings or dashboard. |
| Plain PostgreSQL | As above with a pinned compatible PostgreSQL image, its correct data path, and no TimescaleDB SQL, mount or extension check. |
| Both example services | Use the complete example only when both are needed. |
| Other services | Follow the selected image's contract. Add only necessary files, e.g. `redis/config/`, not another Compose stack. |

For any nonempty selection keep a unique `COMPOSE_PROJECT_NAME`. Pin image versions, bind published ports to loopback, configure readiness and persistent storage where appropriate. Keep credentials out of Git. Do not add extra consoles such as pgAdmin, RedisInsight or Grafana unless requested, even as profiles. A broker's built-in dashboard is not a separate service.

Initialize databases, accounts, grants and extensions through infrastructure provisioning. Never put business DDL in first-boot scripts. Backend owns versioned migrations for tables, indexes and hypertables and grants its runtime role only required access. Verify against both a fresh instance and a reused database; initialization is not an upgrade mechanism.

Rewrite `docker/README.md` for the selected inventory only: purpose, ports, secrets setup, storage, startup, health checks, logs, stop/resume, recreation and data-loss warnings. Remove irrelevant commands and adjust expected counts. On an authorized isolated machine use `docker compose config --quiet` and compare `docker compose config --services` with the requested set. A broker-only setup must not require database credentials. Never auto-run services or tie Docker to application build, test or publish.
