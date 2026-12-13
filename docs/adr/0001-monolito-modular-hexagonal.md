# ADR-001: Monólito modular hexagonal

- Estado: Proposto
- Data: 2026-12-11

## Contexto

Equipa pequena e domínio ainda a estabilizar. As transacções entre contextos têm de ser simples.

## Decisão

Um único repositório e processo de deploy, com um módulo por bounded context dentro de Domain, Application e Infrastructure. API, Worker e Migrator são processos separados que partilham o mesmo código.

## Alternativas rejeitadas

Microserviços (custo operacional alto); um projecto por contexto (cerimónia excessiva no início).

## Consequências

Fronteiras entre módulos protegidas por testes de arquitectura (`tests/Previta.ArchitectureTests`).
