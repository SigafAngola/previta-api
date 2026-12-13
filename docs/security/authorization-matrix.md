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

Cada recusa relevante fica na auditoria com o motivo (`AccessDecision.Reason`).
