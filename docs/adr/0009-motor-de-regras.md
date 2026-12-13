# ADR-009: Motor de regras como dados versionados

- Estado: Proposto
- Data: 2026-12-11

## Contexto

As regras legais mudam e precisam de aprovação jurídica rastreável.

## Decisão

Regras guardadas como parâmetros JSON versionados, com avaliadores em C# por tipo de regra. Cada avaliação guarda versão, entradas e resultado.

## Alternativas rejeitadas

DSL própria; condições dispersas no código.

## Consequências

Novos tipos de regra exigem código e release.
