#!/bin/sh
# Aplica as migrations e cria o primeiro PLATFORM_SUPER_ADMIN (se ainda não existir), com os valores do .env.
# Corra antes de cada deploy da API, com a infraestrutura (docker-compose.yml) já a correr (ADR-015).
#   ./deploy/migrate.sh              usa o .env da raiz do projeto
#   ENV_FILE=outro.env ./deploy/migrate.sh
set -eu
cd "$(dirname "$0")/.."
ENV_FILE=${ENV_FILE:-.env}
[ -f "$ENV_FILE" ] || { echo "Ficheiro $ENV_FILE não encontrado." >&2; exit 1; }

# Lê uma variável do ficheiro sem o executar (os valores podem ter espaços ou caracteres especiais).
get() {
    value=$(grep -E "^$1=" "$ENV_FILE" | tail -n 1 | cut -d= -f2-) || true
    if [ -z "$value" ] && [ "${2:-}" != optional ]; then
        echo "Defina $1 em $ENV_FILE." >&2
        exit 1
    fi
    printf '%s' "$value"
}

IMAGE=$(get MIGRATOR_IMAGE)
NETWORK=$(get INFRA_NETWORK)
DOTNET_ENVIRONMENT=$(get APP_ENVIRONMENT)
DB_HOST=$(get DB_HOST)
DB_PORT=$(get DB_PORT)
DB_NAME=$(get DB_NAME)
DB_OWNER_USER=$(get DB_OWNER_USER)
DB_OWNER_PASSWORD=$(get DB_OWNER_PASSWORD)
Bootstrap__AdminEmail=$(get BOOTSTRAP_ADMIN_EMAIL optional)
Bootstrap__AdminPassword=$(get BOOTSTRAP_ADMIN_PASSWORD optional)
Bootstrap__OrganizationName=$(get BOOTSTRAP_ORGANIZATION_NAME optional)
ConnectionStrings__Previta="Host=$DB_HOST;Port=$DB_PORT;Database=$DB_NAME;Username=$DB_OWNER_USER;Password=$DB_OWNER_PASSWORD"
# Passados ao contentor por nome (-e VAR), para as passwords não aparecerem na lista de processos.
export DOTNET_ENVIRONMENT ConnectionStrings__Previta Bootstrap__AdminEmail Bootstrap__AdminPassword Bootstrap__OrganizationName

docker build --target migrator -t "$IMAGE" .
docker run --rm --network "$NETWORK" \
    -e DOTNET_ENVIRONMENT -e ConnectionStrings__Previta -e Bootstrap__AdminEmail -e Bootstrap__AdminPassword -e Bootstrap__OrganizationName \
    "$IMAGE"
