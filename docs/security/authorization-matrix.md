# Matriz de autorização

Estado em 11/12/2026 (Fase 3, primeira parte). Fonte de verdade: `src/Previta.Domain/Identity/Roles.cs` e `Permissions.cs`. A verificação acontece nos casos de uso (`AccessControl`), não só nos endpoints.

## Permissões por papel

| Papel | Âmbito | platform.tenants.manage | identity.members.read | identity.members.manage | org.companies.read | org.companies.manage |
| --- | --- | --- | --- | --- | --- | --- |
| PLATFORM_SUPER_ADMIN | Plataforma | Sim | | | | |
| PLATFORM_SUPPORT | Plataforma | | | | | |
| TENANT_ADMIN | Tenant | | Sim | Sim | Sim | Sim |
| COMPANY_ADMIN | Tenant | | Sim | | Sim | |
| HR_MANAGER | Tenant | | | | Sim | |
| OCCUPATIONAL_DOCTOR | Tenant | | | | Sim | |
| NURSE | Tenant | | | | Sim | |
| OCCUPATIONAL_TECHNICIAN | Tenant | | | | Sim | |
| RECEPTIONIST | Tenant | | | | Sim | |
| LABORATORY_TECHNICIAN | Tenant | | | | | |
| EMPLOYEE | Tenant | | | | | |
| AUDITOR | Tenant | | Sim | | Sim | |

### Cobrança e limite de colaboradores

| Permissão | Quem | O que permite |
| --- | --- | --- |
| `platform.billing.manage` | PLATFORM_SUPER_ADMIN | Tabela de preços, adesões de todas as empresas, valor por colaborador de cada empresa, acrescentar colaboradores |
| `org.companies.manage` | TENANT_ADMIN | Registar empresa (define o limite inicial) e ver a adesão da empresa (`GET /companies/{id}/subscription`) |
| `org.companies.read` | Papéis de tenant com leitura de empresas | Ver empresa, limite e logotipo, dentro do âmbito da membership |

Ninguém do tenant acrescenta colaboradores nem muda preços: só a equipa PREVITA.

### Suporte (tickets)

| Papel | support.tickets.create | support.tickets.manage | support.tickets.manage_all | support.tickets.clinical_area |
| --- | --- | --- | --- | --- |
| PLATFORM_SUPER_ADMIN | | | Sim | Sim |
| PLATFORM_SUPPORT | | | Sim | Sim |
| TENANT_ADMIN | Sim | Sim | | Sim |
| COMPANY_ADMIN | Sim | Sim | | |
| HR_MANAGER | Sim | Sim | | |
| Restantes papéis de tenant | Sim | | | |

Papéis sem permissões recebem-nas quando os módulos respectivos existirem (clínica, laboratório, portal do trabalhador).

## Regras ABAC

| Regra | Efeito |
| --- | --- |
| Operação de tenant sem tenant activo | 403 `TENANT.REQUIRED` |
| Recurso de outro tenant | 404 (não revela existência) |
| Membership com `companyScope` | Só vê as empresas do âmbito; não cria empresas |
| `companyScope` com empresa de outro tenant | 404 na criação do membro |
| Papel de plataforma numa membership | 400 `IDENTITY.MEMBERSHIP.UNKNOWN_ROLE` |
| Equipa da plataforma a ler dados de tenant | 403: sem membership, sem acesso |
| Adicionar membro já existente noutro tenant | Cria só a membership; nunca altera a password da conta |

| Ticket de suporte que não abriu e não gere | 404 (não revela existência) |
| Ticket da área Clinical sem `support.tickets.clinical_area` | 404, salvo se for o requerente |
| Nota interna num ticket | Só visível a agentes; requerente recebe 403 ao tentar escrever uma |
| Plataforma a ler ou alterar tickets de um tenant | Permitido só a tickets, via `app.support_scope`; cada acesso auditado (ADR-021) |

Cada recusa relevante fica na auditoria com o motivo (`AccessDecision.Reason`).
