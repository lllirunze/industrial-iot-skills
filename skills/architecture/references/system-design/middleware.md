# Local middleware for a digital twin

By team convention every new project includes `docker/` beside `src/` and `tests/`. Preserve existing projects' layouts. Use one `compose.yaml`, one `.env.example` and a `README.md` covering inventory, startup, checks and shutdown. Put service files in subdirectories such as `mqtt/config/` or `postgresql/init/`, not separate stacks. With only in-process simulation or existing external dependencies, keep `services: {}` and document that nothing needs starting.

Docker provisions local databases, roles, grants and extensions. Backend versioned migrations own business tables, indexes and hypertables, including on non-container databases. Keep PLC simulation in Edge or test tools. Backend, Edge and Unity publish independently; design business containers only on explicit request. Pin selected images. Provide an offline export, verification, import and recovery plan only when requested.

For host-based Backend and Edge, one local MQTT broker carries telemetry and receipts. Only Backend needs database access. One PostgreSQL instance can hold business tables and, with the TimescaleDB extension, observation history. Use plain PostgreSQL if no time-series features are needed. Split instances only for demonstrated isolation, load or retention needs. Current state stays in memory by default.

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
