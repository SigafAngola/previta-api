# ADR-013: Dependências mínimas e justificadas

- Estado: Proposto
- Data: 2026-12-11
- Alterado por: [ADR-021](0021-mediador-e-pipeline-de-casos-de-uso.md) (casos de uso passam pelo mediador próprio)

## Contexto

Cada dependência aumenta superfície de ataque e custo de manutenção (DM 6.3).

## Decisão

Apenas: EF Core + Npgsql, EFCore.NamingConventions (snake_case), FluentValidation, Serilog, OpenTelemetry, xUnit, Testcontainers, NetArchTest. Sem MediatR nem AutoMapper: mediador próprio em Application ([ADR-021](0021-mediador-e-pipeline-de-casos-de-uso.md)) e mapeamento manual. Versões geridas centralmente em `Directory.Packages.props`.

## Alternativas rejeitadas

MediatR, AutoMapper.

## Consequências

Qualquer nova dependência exige justificação no PR.
