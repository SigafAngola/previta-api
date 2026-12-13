# ADR-007: Autorização RBAC + ABAC em C#

- Estado: Proposto
- Data: 2026-12-11

## Contexto

As políticas dependem de relações de domínio (contrato, atribuição, âmbito).

## Decisão

Permissões estáveis (RBAC) mais políticas ABAC escritas em C# num serviço de Application, testadas por tabela de decisão.

## Alternativas rejeitadas

Motor externo (OPA, Cedar) no MVP.

## Consequências

Reavaliar um motor externo se as políticas passarem a ser configuráveis por tenant.
