# ADR-002: ASP.NET Core Minimal APIs agrupadas por contexto

- Estado: Proposto
- Data: 2026-12-11

## Contexto

Precisamos de endpoints finos, com bom suporte a OpenAPI e filtros.

## Decisão

Minimal APIs, um ficheiro por contexto em `src/Previta.Api/Endpoints/<Contexto>`. Os endpoints só traduzem HTTP para casos de uso.

## Alternativas rejeitadas

Controllers MVC.

## Consequências

Teste de arquitectura impede que `Previta.Api.Endpoints` use tipos de Domain ou Infrastructure.
