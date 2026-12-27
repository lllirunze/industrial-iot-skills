-- Fresh databases only. Do not give the runtime role ownership or DDL privileges.
\getenv runtime_password BACKEND_DB_PASSWORD
CREATE ROLE twin_backend LOGIN PASSWORD :'runtime_password';
GRANT CONNECT ON DATABASE twin TO twin_backend;
