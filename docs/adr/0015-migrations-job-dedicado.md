# ADR-015: Migrations por job dedicado

- Estado: Proposto
- Data: 2026-12-11

## Contexto

Várias réplicas não podem migrar a base ao arrancar.

## Decisão

Migrations EF Core versionadas no repositório, publicadas como script SQL idempotente no CI e aplicadas pelo `previta-migrator` antes do deploy. Padrão expand/contract.

## Alternativas rejeitadas

Migrar no arranque da API.

## Consequências

Disciplina de compatibilidade entre versões consecutivas.
