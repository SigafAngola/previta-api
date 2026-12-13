# ADR-010: Documentos em object storage S3-compatível

- Estado: Proposto
- Data: 2026-12-11

## Contexto

Binários não devem viver na base de dados (DM 7.5).

## Decisão

Object storage privado S3-compatível, metadados e hash SHA-256 em PostgreSQL, URLs pré-assinadas de 5 minutos.

## Alternativas rejeitadas

bytea em PostgreSQL.

## Consequências

Fornecedor e localização dependem de DP-4. A imagem de desenvolvimento (MinIO ou alternativa) é escolhida na fase de Documentos.
