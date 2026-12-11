# ADR-013: Dependências mínimas e justificadas

- Estado: Proposto
- Data: 2026-12-11

## Contexto

Cada dependência aumenta superfície de ataque e custo de manutenção (DM 6.3).

## Decisão

Apenas: EF Core + Npgsql, EFCore.NamingConventions (snake_case), FluentValidation, Serilog, OpenTelemetry, xUnit, Testcontainers, NetArchTest. Sem MediatR nem AutoMapper: casos de uso invocados directamente e mapeamento manual. Versões geridas centralmente em `Directory.Packages.props`.

## Alternativas rejeitadas

MediatR, AutoMapper.

## Consequências

Qualquer nova dependência exige justificação no PR.
