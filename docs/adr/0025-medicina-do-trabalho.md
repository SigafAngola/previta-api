# ADR-025: Medicina do trabalho — exames, aptidão e papéis clínicos

- Estado: Aceite (dono do produto, 13/12/2026)
- Data: 2026-12-13
- Relaciona-se com: [ADR-005](0005-separacao-clinica.md) (separação clínica), [ADR-022](0022-papeis-admin-manager-user.md) (papéis)

## Contexto

O produto precisa do ciclo do exame de medicina do trabalho: pedir o exame de um trabalhador, marcar a data,
registar os exames complementares (audiometria, espirometria, análises, ...), e o médico emitir a aptidão.
A entidade empregadora tem de saber se o trabalhador está apto e até quando, mas não pode ver dados de saúde.

## Decisão

1. **Catálogo por organização** (`clinical.exam_types`): exames complementares com categoria (Laboratory, Imaging,
   Functional, Clinical, Other). Há um catálogo base de 15 exames que se carrega com `POST /clinical/exam-types/defaults`
   (repetível, não duplica). Desactivar tira das escolhas novas sem mexer nos exames antigos. Nome único por
   organização, sem distinguir maiúsculas.
2. **Exame** (`clinical.exams` + `clinical.exam_items`), agregado `OccupationalExam`:
   - Tipos: Admission, Periodic, ReturnToWork, JobChange, Dismissal, Occasional.
   - Estados: Requested → Scheduled → Completed; Requested/Scheduled → Cancelled (com motivo). Fechado não muda.
   - Só para trabalhadores activos. Cada item guarda o nome do catálogo no momento do pedido.
   - Resultado de cada item: Normal ou Altered, texto opcional e data de realização (não futura).
   - Concluir exige todos os itens com resultado e a aptidão: Fit, FitWithRestrictions (exige restrições),
     TemporarilyUnfit, Unfit. Apto exige validade futura, excepto no exame de saída; Unfit não tem validade.
   - Concorrência optimista: `ActivityAt` muda em cada operação, para a versão subir também quando só mudam itens.
3. **Três papéis clínicos** e seis permissões `clinical.*`:

   | Permissão | ADMIN | MANAGER | USER | DOCTOR | NURSE | TECHNICIAN |
   | --- | --- | --- | --- | --- | --- | --- |
   | `clinical.exams.read` (agenda, estado, aptidão, restrições, validade) | Sim | Sim (âmbito) | Sim (âmbito) | Sim | Sim | Sim |
   | `clinical.exams.manage` (pedir, agendar, escolher itens, cancelar) | Sim | Sim (âmbito) | | Sim | Sim | |
   | `clinical.results.write` (resultados dos itens) | | | | Sim | Sim | Sim |
   | `clinical.records.read` (resultados e notas clínicas) | | | | Sim | Sim | Sim |
   | `clinical.aptitude.issue` (concluir e emitir aptidão) | | | | Sim | | |
   | `clinical.catalog.manage` (catálogo) | Sim | | | Sim | | |

   O âmbito de empresas aplica-se a todos os papéis que o tenham (fora do âmbito: 404). Só um ADMIN atribui papéis
   clínicos (403 `IDENTITY.MEMBERSHIP.CLINICAL_ROLE_ADMIN_ONLY`).
4. **Separação clínica na resposta**: sem `clinical.records.read`, a API devolve `clinicalAccess: false` e põe a null as
   notas clínicas e o resultado, o desfecho e a data de cada item (fica só `hasResult`). A listagem nunca traz dados
   clínicos. Cada `GET /clinical/exams/{id}` com acesso clínico fica na auditoria (`clinical.record_read`).
5. **Persistência**: schema `clinical`, com RLS por tenant nas três tabelas e FKs compostas com o tenant para
   trabalhador, empresa e catálogo.

## Desvio de ADR-005 (temporário)

ADR-005 pede DbContext e papel de base de dados próprios para `clinical`, e cifra de campo nos textos clínicos. Nesta
primeira versão, `clinical` usa o mesmo DbContext e o mesmo papel `previta_app`. A separação é feita na aplicação
(permissões e DTO) e pelo RLS. Fica por fazer:
- papel de base de dados só para o módulo clínico;
- cifra das notas e dos resultados;
- step-up MFA para os papéis clínicos.

## Consequências

- A ficha de aptidão (frontend) mostra só o que a entidade empregadora pode ver: aptidão, restrições, recomendações,
  validade, médico e data.
- A vigilância periódica faz-se com `GET /clinical/exams?expiringBefore=aaaa-mm-dd`: último exame concluído de cada
  trabalhador cuja validade acaba até essa data.
- Anexos (PDF de resultados) ficam para o módulo de Documentos (ADR-010).
