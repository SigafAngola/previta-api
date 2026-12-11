# ADR-014: Convenções de identificadores, datas e enums

- Estado: Proposto
- Data: 2026-12-11

## Contexto

Convenções do DM 7.5.

## Decisão

UUIDv7 gerado na aplicação (`Guid.CreateVersion7`), `DateOnly` para datas civis, `DateTimeOffset` UTC em `timestamptz`, enums gravados como texto, dinheiro em `decimal` (sem valores de facturação, ver ADR-017).

## Alternativas rejeitadas

IDs sequenciais.

## Consequências

—
