# Local middleware for a digital twin

By team convention every new project includes `docker/` beside `src/` and `tests/`. Preserve existing projects' layouts. Use one `compose.yaml`, one `.env.example` and a `README.md` covering inventory, startup, checks and shutdown. Put service files in subdirectories such as `mqtt/config/` or `postgresql/init/`, not separate stacks. With only in-process simulation or existing external dependencies, keep `services: {}` and document that nothing needs starting.

Docker provisions local databases, roles, grants and extensions. Backend versioned migrations own business tables, indexes and hypertables, including on non-container databases. Keep PLC simulation in Edge or test tools. Backend, Edge and Unity publish independently; design business containers only on explicit request. Pin selected images. Provide an offline export, verification, import and recovery plan only when requested.

For host-based Backend and Edge, one local MQTT broker carries telemetry and receipts. Only Backend needs database access. One PostgreSQL instance can hold business tables and, with the TimescaleDB extension, observation history. Use plain PostgreSQL if no time-series features are needed. Split instances only for demonstrated isolation, load or retention needs. Current state stays in memory by default.

## Host contract for new projects

- One private `.env` per host, one tracked blank template. Use `COMPOSE_PROJECT_NAME=crane-prod-01` as an example of project, environment and instance. Require an explicit listener address per endpoint and independently configurable standard ports. Do not assume a host OS, shared LAN access or that credentials may be shared across environments.
- Persistent services use a required absolute host data root, distinct service subdirectories and optional per-service overrides. Pre-provision and verify the actual disk and permissions before startup. Never create missing paths automatically or migrate existing named volumes without explicit approval.
- Pin tested versions. Independent services start in parallel; only real dependencies wait for readiness. Restart exited services unless manually stopped; preserve unhealthy processes for diagnosis. Rotate container logs at 10 MB × 5 files by default, adjustable per service. Derive resource budgets from site capacity and measured workload, not a universal limit.
- Include manual database backup and isolated recovery steps. Scheduled backups, operational scripts and upgrade/rollback plans are opt-in. Keep the normal workflow in native Compose commands.

## Choose by requirement, not by product count

Examples are alternatives, not a mandatory stack. For each addition record the missing capability, owner, storage/retention, license and operating cost. Prefer an existing isolated service where available. Document built-in consoles, but do not add pgAdmin, RedisInsight, Grafana or other management tools, even as disabled profiles, without an explicit request.

| Requirement | Candidates | Decision point |
|---|---|---|
| MQTT device messaging | EMQX, Mosquitto | Dashboard vs. small footprint; check authentication and topic ACLs |
| Business records and trends | PostgreSQL, TimescaleDB | Measure history volume and aggregation needs before adding another store |
| Shared short-lived cache | Valkey, Redis | Only when multiple processes need it; never infer machine safety from cached state |
| Background work or replay | RabbitMQ, NATS JetStream, Kafka | Worker queues vs. retained streams; budget for duplicate handling and disk growth |
| Inspection images and 3D models | S3-compatible object storage such as MinIO | Store object references in PostgreSQL; assign lifecycle and backups |
| Metrics and dashboards | Prometheus, Grafana | Add for service health and trends, not as a replacement for command evidence |
| Central logs and traces | Loki, Tempo, OpenTelemetry Collector | Correlate across processes; limit labels, sensitive fields and retention |
| Identity or HTTP ingress | Keycloak, Caddy, Traefik | Only to reproduce required login or routing; keep admin interfaces private |
| Synthetic telemetry | Node-RED, MQTT simulator | Use fictional IDs on an isolated broker, never bridge to field networks |

Do not add Compose startup to a project target, publish script or application initializer. Verify both applications can build and publish independently without Docker or this directory, and neither output contains local configuration. Runtime connectivity is separate: use host configuration for endpoints. A production rollout needs its own approved networking, credentials, backup and recovery plan.
