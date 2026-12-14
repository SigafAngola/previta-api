# ADR-015: Migrations por job dedicado

- Estado: Proposto
- Data: 2026-12-11

## Contexto

Várias réplicas não podem migrar a base ao arrancar.

## Decisão

Migrations EF Core versionadas no repositório, publicadas como script SQL idempotente no CI e aplicadas pelo `previta-migrator` antes do deploy. Padrão expand/contract.

Excepção opcional (13/12/2026, a pedido do dono do produto): com `MIGRATE_ON_STARTUP=true` no `.env` a API aplica as migrations e cria o administrador inicial antes de aceitar pedidos, usando a ligação do dono do schema (`ConnectionStrings:PrevitaMigrations`). Por omissão é `false`. Serve para desenvolvimento e instalações com uma só réplica; em produção com várias réplicas mantém-se o job dedicado.

## Alternativas rejeitadas

Migrar sempre no arranque da API.

## Consequências

Disciplina de compatibilidade entre versões consecutivas.

Com `MIGRATE_ON_STARTUP=true` a API passa a ter credenciais de DDL; no Docker Compose essas credenciais ficam no ambiente do contentor mesmo com `false`, por isso em produção recomenda-se `false` e `deploy/migrate.sh`. O EF Core serializa migrations concorrentes com um lock na base, mas um arranque lento atrasa a prontidão (`/health/ready`).
