# ADR-020: Métricas com Prometheus e Grafana

- Estado: Aceite (pedido do dono do produto, 11/12/2026)
- Data: 2026-12-11

## Contexto

O dono do produto pediu Grafana com Prometheus no Docker Compose. A API já emite métricas OpenTelemetry.

## Decisão

- A API envia métricas por OTLP (HTTP/protobuf, a cada 15 s) para o receptor OTLP do Prometheus (`--web.enable-otlp-receiver`), configurado em `Observability:PrometheusOtlpEndpoint`. Não é preciso um pacote exportador em pré-lançamento nem um endpoint `/metrics` exposto.
- O Grafana arranca com a datasource Prometheus e o dashboard `PREVITA API` provisionados a partir de `deploy/grafana/`: pedidos por segundo, taxa de 5xx, latência p95 por rota, códigos HTTP (401/403/429 como sinal de segurança), login e refresh, memória e GC.
- As métricas não têm dados pessoais nem clínicos: só rota, método e código HTTP.
- Credenciais do Grafana vêm de `.env`; os valores por omissão do Compose são só para desenvolvimento.

## Alternativas rejeitadas

- `OpenTelemetry.Exporter.Prometheus.AspNetCore`: ainda em pré-lançamento.
- OpenTelemetry Collector no meio: útil mais tarde para traces e logs; desnecessário para métricas no MVP.

## Consequências

- Em produção, o Prometheus e o Grafana ficam numa rede privada, com autenticação, e a retenção é definida com o SLA (DP-11).

## Alertas (13/12/2026)

- Regras do Grafana Alerting provisionadas em ficheiro: API em baixo, 5xx, 4xx anormais, falhas de login e latência p95. Testadas com erros provocados (PostgreSQL parado, logins errados, API parada): os três alertas dispararam e chegaram por email; o de API em baixo também enviou "resolvido".
- Os 401 e 404 fazem parte do uso normal da API; por isso o alerta de 4xx usa percentagem e volume mínimo, em vez de alertar a cada resposta diferente de 200.
- Email por SMTP configurável; Mailpit no Compose para desenvolvimento.
- Limitação: `increase()` não conta os pedidos anteriores à primeira exportação de uma série (arranque da API). Não afecta a operação normal.
