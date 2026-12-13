# ADR-005: Separação clínica física

- Estado: Proposto
- Data: 2026-12-11

## Contexto

A fronteira entre dados clínicos e laborais é o requisito mais sensível do produto.

## Decisão

Schema `clinical` com DbContext e papel de base de dados próprios, DTOs distintos e cifra de campo nos textos clínicos. O papel geral da aplicação não tem GRANT sobre `clinical`.

## Alternativas rejeitadas

Apenas autorização na camada de aplicação.

## Consequências

Consultas que cruzam clínico e laboral passam por casos de uso explícitos.
