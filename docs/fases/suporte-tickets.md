# Área de suporte (tickets)

Pedido do dono do produto em 11/12/2026: utilizadores abrem tickets sobre um ponto específico do sistema e a administração (admin do tenant, gestores) ou a equipa PREVITA (super admin, suporte) responde. Decisões em [ADR-021](../adr/0021-suporte-por-tickets.md).

## Endpoints (`/api/v1/support/tickets`, autenticados)

| Método | Rota | Quem | O que faz |
| --- | --- | --- | --- |
| POST | `/` | Membros com `support.tickets.create` | Abre ticket: `subject`, `message`, `category`, `priority`, `area`, `resourceId` (opcionais excepto os dois primeiros) |
| GET | `/` | Todos (cada um vê o seu âmbito) | Lista paginada com filtros |
| GET | `/counts` | Todos | Total e contagem por estado, no mesmo âmbito |
| GET | `/{id}` | Requerente ou agente | Ticket, conversa, `viewerRole` e `allowedStatuses` |
| POST | `/{id}/messages` | Requerente ou agente | Responde; `internal: true` só para agentes |
| PUT | `/{id}/status` | Requerente (fechar/reabrir) ou agente | Muda o estado |
| PUT | `/{id}/priority` | Agente | Muda a prioridade |
| PUT | `/{id}/assignee` | Agente | Atribui (`assigneeUserId`) ou retira (`null`) |

## Filtros da listagem

Além de `page`, `pageSize`, `sort` e `q` (assunto ou número, ex.: `1024` ou `#1024`), comuns a todas as listagens:
`status` (vários separados por vírgula), `priority`, `category`, `area`, `assigneeUserId`, `assigned` (true/false), `assignedToMe`, `mine`, `requesterUserId`, `resourceId`, `createdFrom`, `createdTo` e `tenantId` (só plataforma).
Ordenação: `number`, `subject`, `status`, `priority`, `createdAt`, `updatedAt`, `lastActivityAt` (omissão `-lastActivityAt`).

## Valores

- `category`: Question, Problem, Incident, AccessRequest, FeatureRequest, Billing, Other (omissão Question)
- `priority`: Low, Normal, High, Urgent (omissão Normal)
- `area`: General, Account, Platform, Organization, Workers, Providers, Scheduling, Clinical, Safety, Compliance, Documents, Billing, Notifications, Integrations (omissão General)
- `status`: Open, InProgress, WaitingOnRequester, Resolved, Closed

## Pendente

- Anexos (fase de Documentos) e notificações por email/SMS quando houver resposta (gateway de notificações).
- Validar que o `assigneeUserId` é um agente do tenant (hoje aceita qualquer utilizador existente).
- Retenção dos tickets (DP-8).
