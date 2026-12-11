# ADR-021: Área de suporte por tickets

- Estado: Proposto
- Data: 2026-12-11

## Contexto

Os utilizadores precisam de pedir ajuda dentro do sistema e indicar o ponto exacto do problema. A ajuda pode vir da administração do próprio tenant (TENANT_ADMIN, COMPANY_ADMIN, HR_MANAGER) ou da equipa PREVITA (PLATFORM_SUPER_ADMIN, PLATFORM_SUPPORT). O documento mestre exige que a plataforma não tenha acesso automático a conteúdo clínico e que qualquer acesso entre tenants seja explícito e auditado.

## Decisão

- Novo contexto `support` (schema próprio) com o agregado `SupportTicket` e as mensagens `TicketMessage`. Cada ticket pertence a um tenant (`ITenantOwned`), tem número legível global (sequência a partir de 1000), assunto, categoria, prioridade, estado, área do sistema (`TicketArea`) e um `resourceId` opcional do registo concreto. A área e o `resourceId` só encaminham: nunca dão acesso ao recurso referido.
- Estados: Open, InProgress, WaitingOnRequester, Resolved, Closed (final). Resposta pública de um agente passa a WaitingOnRequester; resposta do requerente reabre um ticket resolvido ou à espera; atribuir passa Open a InProgress. O requerente só pode fechar ou reabrir um ticket resolvido.
- Permissões: `support.tickets.create` (todos os papéis de tenant), `support.tickets.manage` (TENANT_ADMIN, COMPANY_ADMIN, HR_MANAGER), `support.tickets.manage_all` (PLATFORM_SUPER_ADMIN, PLATFORM_SUPPORT) e `support.tickets.clinical_area` (TENANT_ADMIN e papéis de plataforma). Quem não tem `clinical_area` não vê tickets da área Clinical, salvo os que abriu.
- Notas internas (`internal = true`) só são visíveis a agentes.
- Acesso da plataforma entre tenants: o interceptor da ligação define `app.support_scope = 'all'` só quando o utilizador autenticado tem papel de plataforma com `support.tickets.manage_all`. As políticas RLS de `support.tickets` e `support.ticket_messages` aceitam o tenant activo ou esse âmbito; nenhuma outra tabela o lê. Cada leitura e alteração feita pela plataforma é auditada com o motivo "acesso de suporte da plataforma".
- A aplicação não apaga tickets nem mensagens (sem GRANT DELETE).

## Alternativas rejeitadas

- Dar à plataforma memberships temporárias em cada tenant para responder: dava-lhe também acesso a empresas e membros, mais do que o suporte precisa.
- Tickets sem tenant, numa tabela global: perdia o isolamento por RLS e a ligação ao cliente pagador.

## Consequências

- O texto dos tickets é escrito por pessoas e pode trazer dados pessoais; a API avisa para não incluir dados clínicos, mas não o consegue impedir. Retenção própria do suporte a definir (DP-8).
- Anexos (prints) ficam para a fase de Documentos (object storage, ADR-010).
- Notificações de novas respostas podem usar o gateway de notificações quando existir, a partir dos eventos de domínio `SupportTicket*`.
