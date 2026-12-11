# ADR-012: Auditoria append-only com hash encadeado

- Estado: Proposto
- Data: 2026-12-11

## Contexto

A auditoria tem de ser verificável e de acesso restrito.

## Decisão

Schema `audit`, papel só com INSERT, hash encadeado por tenant, partição mensal.

## Alternativas rejeitadas

Usar logs aplicacionais como auditoria.

## Consequências

Volume alto; retenção própria a definir (DP-8).
