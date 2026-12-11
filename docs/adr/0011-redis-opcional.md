# ADR-011: Redis opcional

- Estado: Proposto
- Data: 2026-12-11

## Contexto

Com uma única réplica não há necessidade de estado partilhado.

## Decisão

Redis só para rate limit distribuído e cache, nunca fonte de verdade. Rate limit em memória enquanto houver uma réplica.

## Alternativas rejeitadas

Redis obrigatório.

## Consequências

Introduzir quando houver mais de uma réplica.
