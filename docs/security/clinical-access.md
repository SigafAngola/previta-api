# Acesso clínico (medicina do trabalho)

Estado em 13/12/2026. Decisão em [ADR-025](../adr/0025-medicina-do-trabalho.md). Fonte de verdade: `src/Previta.Domain/Identity/Roles.cs` e `Permissions.cs`.

## O que cada papel faz nos exames

| Papel | Vê exames | Pede, agenda e cancela | Regista resultados | Vê resultados e notas | Emite aptidão | Gere o catálogo |
| --- | --- | --- | --- | --- | --- | --- |
| ADMIN | Todos | Sim | Não | Não | Não | Sim |
| MANAGER | Das suas empresas | Das suas empresas | Não | Não | Não | Não |
| USER | Do seu âmbito | Não | Não | Não | Não | Não |
| DOCTOR (médico do trabalho) | Do seu âmbito | Sim | Sim | Sim | **Sim** | Sim |
| NURSE (enfermeiro) | Do seu âmbito | Sim | Sim | Sim | Não | Não |
| TECHNICIAN (técnico de exames) | Do seu âmbito | Não | Sim | Sim | Não | Não |

"Do seu âmbito": todas as empresas, ou só as da membership quando tem âmbito.

## Regras

| Regra | Efeito |
| --- | --- |
| Exame ou trabalhador de outra organização, ou de empresa fora do âmbito | 404 |
| Sem `clinical.records.read` | `clinicalAccess: false`; notas e resultados a null (só `hasResult`) |
| Leitura de um exame com acesso clínico | Auditoria `clinical.record_read` (quem, que exame, quando) |
| MANAGER (ou qualquer membro com âmbito) a atribuir DOCTOR, NURSE ou TECHNICIAN | 403 `IDENTITY.MEMBERSHIP.CLINICAL_ROLE_ADMIN_ONLY` |
| Alterar exame concluído ou cancelado | 409 `CLINICAL.EXAM.CLOSED` |
| Concluir com exames complementares sem resultado | 422 `CLINICAL.EXAM.RESULTS_PENDING` |

## Endpoints

| Endpoint | Permissão |
| --- | --- |
| `GET /clinical/exam-types` | clinical.exams.read |
| `POST /clinical/exam-types`, `POST .../defaults`, `PATCH /clinical/exam-types/{id}`, `POST .../activate`, `POST .../deactivate` | clinical.catalog.manage |
| `GET /clinical/exams`, `GET /clinical/exams/{id}` | clinical.exams.read (dados clínicos só com clinical.records.read) |
| `POST /clinical/exams`, `POST .../schedule`, `POST .../items`, `DELETE .../items/{itemId}`, `POST .../cancel` | clinical.exams.manage |
| `PUT /clinical/exams/{id}/items/{itemId}/result` | clinical.results.write |
| `POST /clinical/exams/{id}/complete` | clinical.aptitude.issue |
