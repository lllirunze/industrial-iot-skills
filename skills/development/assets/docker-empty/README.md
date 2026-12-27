# Local infrastructure

No local services are configured. There is nothing to start or stop. Docker, credentials and a local `.env` are not required. Build and publish applications independently.

When adding a service, keep `compose.yaml` as the single entry point. Put its files under its own directory and list only non-secret examples in `.env.example`. Keep `.env` out of Git. Replace this note with the service inventory, host endpoints, prerequisites, checks, start/stop and data recovery instructions before use.
