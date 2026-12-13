#!/bin/sh
# Corre uma vez, quando o volume do PostgreSQL é criado (docker-entrypoint-initdb.d).
# Cria o utilizador de login da aplicação (sem superutilizador, sem BYPASSRLS) e junta-o ao papel previta_app,
# que recebe as permissões nas migrations. A password vem de PREVITA_API_DB_PASSWORD.
set -eu
psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" \
     -v app_password="$PREVITA_API_DB_PASSWORD" <<'SQL'
DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'previta_app') THEN
        CREATE ROLE previta_app NOLOGIN;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'previta_api') THEN
        CREATE ROLE previta_api LOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE;
    END IF;
END
$$;
ALTER ROLE previta_api PASSWORD :'app_password';
GRANT previta_app TO previta_api;
SQL
