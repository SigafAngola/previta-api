#!/bin/sh
# Corre uma vez, quando o volume do PostgreSQL é criado (docker-entrypoint-initdb.d).
# Cria o utilizador de login da aplicação (sem superutilizador, sem BYPASSRLS) e junta-o ao papel previta_app,
# que recebe as permissões nas migrations. Nome e password vêm do .env (DB_APP_USER e DB_APP_PASSWORD,
# passados pelo docker-compose.yml como APP_DB_USER e PREVITA_API_DB_PASSWORD).
set -eu
psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" \
     -v app_user="${APP_DB_USER:-previta_api}" -v app_password="$PREVITA_API_DB_PASSWORD" <<'SQL'
SELECT NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'previta_app') AS create_group \gset
\if :create_group
    CREATE ROLE previta_app NOLOGIN;
\endif
SELECT NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = :'app_user') AS create_login \gset
\if :create_login
    CREATE ROLE :"app_user" LOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE;
\endif
ALTER ROLE :"app_user" PASSWORD :'app_password';
GRANT previta_app TO :"app_user";
SQL
