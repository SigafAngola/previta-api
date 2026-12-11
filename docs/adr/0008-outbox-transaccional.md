# ADR-008: Outbox transaccional em PostgreSQL

- Estado: Proposto
- Data: 2026-12-11

## Contexto

Eventos de domínio e notificações têm de ser consistentes com a transacção que os origina.

## Decisão

Tabela outbox gravada na mesma transacção e processada pelo Worker com polling `FOR UPDATE SKIP LOCKED`.

## Alternativas rejeitadas

RabbitMQ ou Kafka no MVP.

## Consequências

Latência de segundos nas notificações, aceitável.
