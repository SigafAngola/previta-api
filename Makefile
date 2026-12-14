# Atalhos do Docker. Todos os valores vêm do .env (ver .env.example).
#   make run    infraestrutura + migrations + API e worker (constrói as imagens)
#   make stop   pára tudo, sem apagar dados
#   make logs   segue os logs da API e do worker
#   make ps     estado dos contentores
INFRA := docker compose
APP   := docker compose -f docker-compose.prod.yml

.DEFAULT_GOAL := run
.PHONY: run infra api stop logs ps

run: infra api
	@$(APP) ps api

# Espera pelo PostgreSQL saudável antes de seguir para as migrations.
infra:
	$(INFRA) up -d --wait

# O migrator corre primeiro; a API e o worker só arrancam se as migrations correrem bem.
api:
	$(APP) up -d --build

stop:
	$(APP) stop
	$(INFRA) stop

logs:
	$(APP) logs -f api worker

ps:
	@$(INFRA) ps
	@$(APP) ps -a
