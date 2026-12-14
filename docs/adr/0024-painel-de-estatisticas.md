# ADR-024: Painel de estatísticas

- Estado: Aceite (dono do produto, 13/12/2026)
- Data: 2026-12-13

## Contexto

O dono do produto pediu um painel de estatísticas na API e no frontend. Os números têm de respeitar as mesmas regras de acesso das listagens: tenant activo (RLS), âmbito de empresas (ABAC) e permissões.

## Decisão

1. **Um único endpoint de leitura**, `GET /api/v1/statistics/overview`, com `org.companies.read` (todos os papéis). Devolve, num pedido:
   - empresas (total, activas, inactivas, com limite, no limite);
   - trabalhadores (total, activos, inactivos, capacidade e ocupação das empresas com limite);
   - admissões por mês (12 meses, com zeros);
   - as 8 empresas activas com mais trabalhadores e o respectivo limite;
   - as 8 funções mais frequentes, mais as restantes e as que não têm função.
2. **Secções por permissão.**
   - `members` (utilizadores activos por papel e revogados) só com `identity.members.read`.
   - `errors` (erros dos últimos 30 dias por dia, 4xx e 5xx, e os códigos mais frequentes) só com `org.support.read`. Os erros seguem a mesma regra de visibilidade do suporte (ADR-023), partilhada em `ErrorReportVisibility`.
   - Sem a permissão, a secção vem `null`, nunca com zeros: o frontend distingue "não tem acesso" de "não há dados".
3. **Âmbito.**
   - Quem tem âmbito de empresas (MANAGER, USER limitado) só conta as suas empresas e os seus trabalhadores.
   - Nos utilizadores, só conta as memberships contidas no seu âmbito, a mesma regra da listagem de membros.
   - `scoped: true` avisa o cliente.
4. **Agregações em SQL** (GROUP BY via EF Core) atrás da porta `IStatisticsReader`, sujeitas ao filtro de tenant e às políticas RLS. Os períodos são em UTC. O caso de uso preenche os meses e dias sem registos.

## Consequências

- Sem tabelas novas nem cache: os números são sempre actuais, com algumas consultas agregadas por pedido. Se o volume crescer, entra uma vista materializada ou cache por tenant.
- Dias e meses em UTC: um erro às 00:30 em Luanda conta no dia anterior.
