# Dados de demonstração do PREVITA

Guia para fazer a demonstração do sistema com os dados que o seed cria: quem entra, o que cada perfil vê e um roteiro do que mostrar.

> **Só para demonstração e desenvolvimento.** O seed nunca corre em `Production`. Todos os emails são `@demo.previta.local`, os NIF e os números de BI são fictícios.

## 1. Como activar

No `.env` da API:

```env
SEED_DEMO_DATA=true
SEED_DEMO_PASSWORD=Demo-Previta-2026
```

Depois corra `make run`. O migrator aplica as migrations e cria os dados. O log mostra "Dados de demonstração criados: 3 organizações e 16 utilizadores".

- **O seed é idempotente.** Se a organização `clinica-demo` já existir, não recria nada. Só carrega os comprovativos dos exames nas organizações de demonstração que ainda não tenham nenhum (bases semeadas antes desta funcionalidade).
- **Para começar do zero**, apague a base (`DB_NAME` no `.env`), volte a criá-la e corra `make run`.
- **As datas dependem do dia do seed.** Os exames vencidos, a vencer e marcados são calculados a partir desse dia. Por isso, num dia de demonstração convém semear na véspera ou no próprio dia.

| Serviço | Endereço |
|---|---|
| Aplicação (frontend) | http://127.0.0.1:3001 |
| API | http://127.0.0.1:8080 |
| Emails enviados (Mailpit) | http://127.0.0.1:8025 |

## 2. Utilizadores

**Password de todos: `Demo-Previta-2026`**

### Equipa PREVITA (plataforma)

| Email | Nome | Papel | Para mostrar |
|---|---|---|---|
| `plataforma@demo.previta.local` | Paulo Plataforma | PLATFORM_SUPER_ADMIN | Organizações clientes, tabela de preços, pedidos de suporte de todas as organizações |
| `suporte@demo.previta.local` | Sofia Suporte | PLATFORM_SUPPORT | Responde aos pedidos de suporte de todas as organizações (não vê os dados das organizações) |

### Clínica Demo SHST (a organização principal)

| Email | Nome | Papel | Âmbito | Para mostrar |
|---|---|---|---|---|
| `admin@demo.previta.local` | Ana Admin | TENANT_ADMIN | Todas as empresas | Gestão completa: empresas, licenças, membros, catálogo, exames, suporte. **Não** vê dados de saúde |
| `gestor@demo.previta.local` | Gustavo Gestor | COMPANY_ADMIN | Petro Serviços + Logística Benguela | Administrador do lado do **cliente**: só vê as suas 2 empresas e pede exames |
| `rh@demo.previta.local` | Rui Recursos Humanos | HR_MANAGER | Construções Kwanza | RH do **cliente**: gere trabalhadores, pede exames e vê as marcações feitas pela clínica |
| `medico@demo.previta.local` | Dra. Marta Médica | OCCUPATIONAL_DOCTOR | Todas | Pede, marca e realiza exames, vê resultados e notas clínicas, emite a aptidão. Cédula OMA-2041 |
| `enfermeiro@demo.previta.local` | Elias Enfermeiro | NURSE | Todas | Pede, marca e realiza exames e vê dados clínicos; não emite aptidão. Cédula OEA-7310 |
| `tecnico@demo.previta.local` | Tânia Técnica de SHST | OCCUPATIONAL_TECHNICIAN | Todas | Consulta empresas, trabalhadores e o estado e a aptidão dos exames |
| `rececao@demo.previta.local` | Rita Recepção | RECEPTIONIST | Todas | Marca e remarca exames (agenda da clínica) |
| `laboratorio@demo.previta.local` | Lucas Laboratório | LABORATORY_TECHNICIAN | Todas | Pede, marca e regista resultados dos exames complementares; não emite aptidão. Cédula TDT-0458 |
| `colaborador@demo.previta.local` | Carla Colaboradora | EMPLOYEE | Construções Kwanza | Só abre pedidos de suporte |
| `auditor@demo.previta.local` | Augusto Auditor | AUDITOR | Todas | Só leitura, sem dados de saúde |
| `multi@demo.previta.local` | Mário Multi-organização | TENANT_ADMIN aqui e HR_MANAGER na Saúde Laboral Demo | — | Utilizador com **duas organizações**: escolhe a organização depois de entrar |

### Saúde Laboral Demo (segunda organização)

| Email | Nome | Papel | Para mostrar |
|---|---|---|---|
| `admin-b@demo.previta.local` | Beatriz Admin | TENANT_ADMIN | Isolamento entre organizações: não vê nada da Clínica Demo |
| `medico-b@demo.previta.local` | Dr. Bernardo Médico | OCCUPATIONAL_DOCTOR | Equipa clínica da segunda organização. Cédula OMA-3187 |

### Clínica Nova do Lubango (organização nova, suspensa)

| Email | Nome | Papel | Para mostrar |
|---|---|---|---|
| `admin-c@demo.previta.local` | Carlos Admin | TENANT_ADMIN | Organização acabada de criar: fica **suspensa** até a licença ser aprovada; só consegue submeter o comprovativo |

O administrador inicial do sistema, o `BOOTSTRAP_ADMIN_EMAIL` do `.env`, continua a existir e mantém a sua própria password.

## 3. Organizações e empresas

Tabela de preços de demonstração: adesão anual de 200 000 Kz e 1 500 Kz por colaborador.

### Clínica Demo SHST (`clinica-demo`), activa

| Empresa | NIF | Estado | Limite contratado | Trabalhadores activos | Licença |
|---|---|---|---|---|---|
| Construções Kwanza, Lda | 5417000101 | Activa | 120 | 40 (+2 inactivos) | Activa 1 ano; tem no histórico a licença do ano anterior |
| Petro Serviços do Lobito, SA | 5417000202 | Activa | 450 | 57 (+3 inactivos) | Activa 1 ano |
| Agro Huambo, Lda | 5417000303 | Activa | 60 | 25 (+1 inactivo) | Activa 1 ano |
| Logística Benguela, Lda | 5417000404 | Activa | 35 | 21 (+1 inactivo) | Activa 1 ano |
| Hotel Miramar Luanda, SA | 5417000707 | **Inactiva** | 80 | 0 | **Sem licença**: serve para demonstrar o licenciamento |

### Saúde Laboral Demo (`saude-laboral-demo`), activa

| Empresa | NIF | Estado | Limite | Trabalhadores activos | Licença |
|---|---|---|---|---|---|
| Pescas do Namibe, Lda | 5417000505 | Activa | 80 | 29 (+1 inactivo) | **Termina daqui a 20 dias** (aviso de renovação) |
| Diamantes Lunda Serviços, SA | 5417000606 | Activa | 300 | 43 (+2 inactivos) | Activa 1 ano |

### Clínica Nova do Lubango (`clinica-nova-demo`), suspensa

Não tem licença nem empresas.

Todas as empresas têm logótipo, contactos, adesão anual e o email de contacto `rhXXXX@demo.previta.local`.

## 4. Trabalhadores e exames

- **Trabalhadores:** 150 na Clínica Demo e 75 na Saúde Laboral, com nomes angolanos, BI fictício e funções do sector de cada empresa (pedreiro, operador de plataforma, tractorista, motorista de pesados, pescador, mineiro…). Alguns estão inactivos porque saíram da empresa.
- **Dados pessoais:** cada trabalhador tem género, data de nascimento (20 a 59 anos), morada em Angola, telefone e número de colaborador com o prefixo da empresa (ex.: `CK-0041`). Dois em cada três têm email.
  - **Obrigatórios:** nome, nº do BI, género, data de nascimento e morada.
  - **Opcionais:** nº de colaborador, função/cargo, telefone e email.
  - **Regras:**
    - idade entre 14 e 100 anos;
    - o BI é único na organização;
    - o nº de colaborador é único na empresa;
    - o BI e o nº de colaborador são guardados em maiúsculas e o email em minúsculas.
  - **Importação em massa:** o modelo CSV (`/modelos/modelo-colaboradores.csv`) tem as colunas Nome; BI; Género; Data de nascimento; Morada; Função; Telefone; Email; Nº colaborador.
    - Género aceita M/F ou Masculino/Feminino.
    - Data no formato DD/MM/AAAA.
- **Catálogo clínico:** os 15 exames base (exame clínico geral, acuidade visual, audiometria, espirometria, ECG, raio-X do tórax, hemograma, glicemia, perfil lipídico, função renal e hepática, urina, malária, álcool e drogas, avaliação psicológica). A Clínica Demo tem também "Avaliação para trabalho em altura" (activo) e "Prova de esforço" (desactivado).

Exames da **Clínica Demo SHST** (157 no total; a Saúde Laboral tem 79 com a mesma distribuição):

| Situação | Quantos | Notas |
|---|---|---|
| Concluídos | 122 | Com resultados de todos os exames complementares e ficha de aptidão |
| ↳ Apto | 86 | |
| ↳ Apto com restrições | 21 | Ex.: "Não trabalhar em altura acima de 2 metros", "protecção auricular obrigatória" |
| ↳ Inapto temporariamente | 10 | Reavaliar após tratamento |
| ↳ Inapto | 5 | Proposta de reafectação |
| Trabalhadores com aptidão **vencida** | 29 | O último exame tem mais de um ano |
| Trabalhadores com aptidão **a vencer em 30 dias** | 17 | Para mostrar os avisos de renovação |
| **Marcados** | 14 | Nas próximas duas semanas. Uns foram pedidos pelo cliente e marcados pela clínica, outros foram marcados pela clínica sem pedido |
| ↳ Em curso | 7 | Marcados para hoje, com parte dos resultados já registada |
| **Pedidos sem data** | 14 | Pedidos do RH ou do administrador da empresa, à espera de marcação pela clínica |
| Cancelados | 7 | Motivo: "O trabalhador estava de férias; remarcar no regresso." |

Tipos de exame: periódico, admissão, regresso ao trabalho e ocasional. Cerca de um quarto dos exames concluídos tem um resultado alterado, por exemplo "Hipoacusia ligeira bilateral aos 4 kHz" ou "Glicemia 128 mg/dL".

### Regra: o cliente pede, a clínica marca

- A **empresa cliente** (`rh`, `gestor`) **pede** exames sem data, escolhe os exames complementares e pode cancelar o pedido.
- A **prestadora**, ou seja a clínica (`admin`, `rececao` e todo o corpo clínico: `medico`, `enfermeiro`, `laboratorio`), **pede, marca e remarca** a data e a hora. Pode marcar com ou sem pedido prévio.
- Todo o corpo clínico **realiza** os exames marcados (botão **Realizar** na lista de exames) e regista os resultados. Só o **médico** conclui o exame e emite a ficha de aptidão.
- Quando a clínica marca sem pedido, o RH **vê a marcação** na lista de exames dos seus trabalhadores.
- Os resultados e as notas clínicas só são visíveis à equipa clínica. O RH vê o estado, a data, a aptidão, as restrições e a validade.

### Comprovativo do exame (para a IGT)

- No detalhe do exame, o **médico** carrega o comprovativo: a ficha de aptidão assinada ou o relatório. Aceita PDF, PNG ou JPEG, até 10 MB.
- Depois de concluído o exame, **só o médico que o concluiu** pode carregar ou substituir o comprovativo. Enfermeiro, receção e RH não carregam. Um exame cancelado não leva comprovativo.
- Todos os que vêem o exame, incluindo o **RH**, abrem e descarregam o comprovativo para apresentar à Inspecção Geral do Trabalho e para ficar guardado no sistema. Cada carregamento e cada descarga ficam na auditoria.
- No seed, três em cada quatro exames concluídos já têm uma ficha de aptidão em PDF (de demonstração, sem valor legal). Os restantes ficam sem comprovativo, para mostrar o carregamento ao vivo.

### Exames vencidos e a vencer, conformidade

Menu **Saúde ocupacional → Vencidos e a vencer** (`/vigilancia`). Mostra um trabalhador activo por linha e conta pelo último exame concluído de cada um. As regras:

| Situação | Regra |
|---|---|
| **Vencido** | A data de validade da aptidão já passou |
| **A vencer** (alerta) | Vence nos próximos 30 dias (um mês) |
| **Sem exame** | Nunca concluiu um exame |
| **Válido** | Vence daqui a mais de 30 dias |
| **Em falta** (não conforme) | Vencido ou sem exame |
| **Aprovado** | Último exame: apto ou apto com restrições |
| **Reprovado** | Último exame: inapto temporariamente ou inapto |

- **Conformidade:** percentagem de trabalhadores activos que não estão em falta. A cor muda conforme o valor: boa a partir de 90%, a melhorar entre 70% e 89%, crítica abaixo de 70%. O texto diz sempre o nível.
- **Alertas:**
  - faixa vermelha quando há exames vencidos;
  - faixa laranja quando há exames prestes a vencer.
  - Aparecem também no painel inicial e cada uma leva à lista filtrada.
- **Filtros:** separadores Vencidos, A vencer, Sem exame, Em falta e Válidos; empresa; aprovados ou reprovados; pesquisa por nome ou documento. A ordem por omissão é a urgência: sem exame, depois vencidos há mais tempo, depois os que vencem mais cedo.
- **Cada linha mostra:**
  - o prazo ("Vence em 12 dias", "Vencido há 3 dias");
  - o resultado, com as restrições;
  - o último exame e se tem comprovativo;
  - o próximo exame, que pode ser:
    - "Marcado" com a data;
    - "Pedido, a aguardar marcação";
    - o botão **Pedir exame**, que abre o pedido já com o trabalhador escolhido.
- O RH só vê as suas empresas. O mapa de aptidão em CSV inclui as colunas "Conforme" e "Resultado".

### Corpo clínico

Menu **Saúde ocupacional → Corpo clínico** (`/corpo-clinico`). Lista os médicos, enfermeiros e técnicos de laboratório da organização, com a cédula profissional, a especialidade, o telefone e, para os médicos, quantos exames concluíram.

- **Registar profissional** (só o `admin`): cria a conta, dá o papel clínico em toda a organização e guarda a cédula (nº de inscrição na Ordem dos Médicos ou dos Enfermeiros de Angola). A pessoa recebe o email de boas-vindas no Mailpit.
- Quem foi adicionado em **Membros** com papel clínico aparece com a cédula "Em falta". Uma faixa avisa o administrador, que a regista no detalhe do profissional.
- A cédula é única na organização. O corpo clínico e a receção vêem a lista; o RH não.
- No seed, os quatro profissionais já têm cédula: `medico` OMA-2041, `enfermeiro` OEA-7310, `laboratorio` TDT-0458 e `medico-b` OMA-3187.

### Resumo semanal ao RH (email)

- Todas as **segundas-feiras às 07:00** (hora de Luanda), o worker envia a cada **RH** e **administrador de empresa** um resumo das suas empresas: conformidade, exames vencidos, a vencer em 30 dias e trabalhadores sem exame, com a lista dos mais urgentes (até 30 de cada) e um botão para "Vencidos e a vencer".
- Um envio por pessoa e por semana, mesmo que o worker reinicie. Se o worker estiver parado à hora certa, envia quando voltar, na mesma semana. Sem nada a reportar, não envia.
- Na demonstração, os emails de `rh`, `gestor` e `multi` aparecem no Mailpit (http://127.0.0.1:8025). Desliga-se com `SURVEILLANCE_DIGEST_ENABLED=false`.

### Relatórios e estatísticas

Menu **Saúde ocupacional → Relatórios** (`/relatorios`), para todos os papéis que vêem exames. O RH e o gestor só vêem e exportam as suas empresas. A clínica vê todas.

- **Indicadores:**
  - conformidade (%);
  - em falta (vencidos e sem exame);
  - a vencer em 30 dias;
  - aprovados e reprovados;
  - pedidos por marcar;
  - marcados nos próximos 7 dias e marcados com data já passada;
  - % de exames concluídos com comprovativo.
- **Gráficos:**
  - situação dos trabalhadores (válido, a vencer, vencido, sem exame);
  - aprovados e reprovados (por aptidão);
  - exames concluídos por mês (12 meses);
  - exames por motivo.
- **Vigilância por empresa:** uma tabela com activos, conformidade, a vencer, vencidos, sem exame, aprovados, reprovados e pendentes. As empresas com pior conformidade aparecem primeiro. Cada empresa tem um botão para descarregar o seu mapa.
- **Exportações em CSV** (abrem no Excel). Só levam a aptidão, as restrições e a validade, nunca resultados nem notas clínicas. Cada exportação fica na auditoria.
  - *Mapa de aptidão (IGT):* um trabalhador activo por linha. Inclui situação, aptidão, restrições, validade, último exame, médico, se tem comprovativo e próximo exame marcado.
  - *Exames:* um exame por linha. Filtros por empresa, período e estado.
- O **painel** inicial mostra também "Conformidade", "Exames por marcar" e os alertas de vencidos e a vencer.

## 5. Pedidos de suporte

| N.º | Organização | Assunto | Estado | Para mostrar |
|---|---|---|---|---|
| 1 | Clínica Demo | Não consigo ver os trabalhadores da Construções Kwanza | Em tratamento, atribuído à Ana Admin | Nota interna (só agentes) |
| 2 | Clínica Demo | Como actualizo o meu número de telefone? | A aguardar resposta | O agente respondeu ao colaborador |
| 3 | Clínica Demo | Sugestão: filtro por tipo de exame | Aberto | Pedido do médico |
| 4 | Clínica Demo | Resultados de audiometria não ficam gravados | Aberto, **urgente**, área clínica | Só agentes com acesso à área clínica o vêem |
| 5 | Clínica Demo | Relatório de aptidões em falta | Resolvido | |
| 6 | Clínica Demo | Esqueci-me da palavra-passe | Fechado | Fechado pelo próprio requerente |
| 1 | Saúde Laboral | Pedido de acesso para nova técnica de SHST | Aberto | |
| 2 | Saúde Laboral | Renovação da licença da Pescas do Namibe | A aguardar resposta, atribuído à Sofia Suporte | Resposta da equipa PREVITA |

A equipa PREVITA (`plataforma`, `suporte`) vê os 8 pedidos. A Ana Admin vê os 6 da sua organização. Cada membro sem papel de agente vê só os que abriu.

## 6. Roteiro sugerido para a demonstração

1. **Painel (`admin`).** Estatísticas da organização: empresas, trabalhadores por empresa e funções mais comuns.
2. **Empresas (`admin`).** Abra a Construções Kwanza e mostre o logótipo, os contactos, o limite contratado e a adesão anual. Abra depois o Hotel Miramar, que está inactivo: em **Licenças**, carregue um PDF como comprovativo e aprove-o. A empresa fica activa e o email de boas-vindas aparece no Mailpit, com o logótipo PreVita, o limite de colaboradores e o período da licença.
3. **Trabalhadores (`rh`).** O RH da Kwanza só vê os 40 trabalhadores da Kwanza. Mostre a pesquisa e a importação em massa.
4. **Pedir exame (`rh`).** Em Exames, abra "Solicitar exame": o formulário **não tem data**, porque quem marca é a clínica. Mostre também as marcações que a clínica já fez para trabalhadores da Kwanza.
5. **Marcar (`rececao`).** Abra um dos pedidos sem data e marque-o. Volte ao `rh`: a marcação já aparece.
6. **Resultados (`laboratorio`).** Num exame em curso, registe os resultados que faltam.
7. **Aptidão (`medico`).** Conclua o exame com "Apto com restrições" e veja os resultados e as notas clínicas. Compare com o `rh`, que vê só a aptidão e as restrições.
8. **Comprovativo (`medico` e `rh`).** Com o `medico`, abra um exame que acabou de concluir e carregue um PDF em "Comprovativo do exame". Com o `rh`, abra o mesmo exame e descarregue o comprovativo para a IGT. Mostre que o `enfermeiro` não tem o formulário de carregamento.
9. **Relatórios (`rh` e `admin`).** Em Relatórios, o `rh` vê a vigilância só da Construções Kwanza e descarrega o mapa de aptidão. O `admin` vê todas as empresas, ordenadas pelas que precisam de mais atenção, e exporta os exames de um período.
10. **Vencidos e a vencer (`rh` e `admin`).** No painel aparecem os alertas. Abra "Vencidos e a vencer": mostre a conformidade, os separadores (vencidos, a vencer, sem exame, em falta) e o filtro de aprovados e reprovados. Num vencido sem pedido, carregue em **Pedir exame**. Com o `admin`, escolha uma empresa para ver a conformidade dela.
11. **Licenças.** A Pescas do Namibe (`admin-b`) tem a licença a terminar em 20 dias. A Clínica Nova (`admin-c`) está suspensa e só consegue submeter o comprovativo da licença da organização.
12. **Isolamento.** Com `admin-b`, mostre que nenhuma empresa ou trabalhador da Clínica Demo aparece. Com `multi`, mostre a escolha entre as duas organizações.
13. **Suporte.** O `colaborador` abre um pedido e o `admin` responde com uma nota interna e outra pública. Com `suporte`, mostre a vista de todas as organizações.
14. **Plataforma (`plataforma`).** Organizações clientes (criar uma nova, que nasce suspensa) e tabela de preços.
15. **Recuperação de palavra-passe.** Use "Esqueceu-se da palavra-passe?" no ecrã de entrada: o código chega ao Mailpit.
16. **Corpo clínico (`admin` e `medico`).** Em Corpo clínico, registe um médico novo com a cédula. Entre com ele, peça um exame, marque-o e, na lista de exames, carregue em **Realizar**: registe os resultados e emita a ficha de aptidão.
17. **Resumo semanal (Mailpit).** Mostre o email de segunda-feira do `rh`, com a conformidade e os vencidos da Kwanza.

## 7. Onde está o código

- Seed: `src/Previta.Infrastructure/Seeding/DemoDataSeeder.cs`
- Logótipos das empresas: `src/Previta.Infrastructure/Seeding/Logos/`
- Teste do seed: `tests/Previta.IntegrationTests/DemoDataTests.cs`
- Comprovativo do exame: `src/Previta.Domain/Clinical/Exams/ExamDocument.cs` e `src/Previta.Application/Clinical/Exams/UploadExamDocument/`
- Relatórios: `src/Previta.Application/Reports/` (CSV) e `src/Previta.Infrastructure/Persistence/Repositories/StatisticsReader.cs` (estatísticas clínicas)
- Corpo clínico: `src/Previta.Domain/Clinical/Staff/ClinicalProfessional.cs` e `src/Previta.Application/Clinical/Staff/`
- Resumo semanal: `src/Previta.Application/Clinical/Surveillance/Digest/SendSurveillanceDigests.cs` e `src/Previta.Worker/SurveillanceDigestWorker.cs`
- Testes: `tests/Previta.IntegrationTests/ExamDocumentTests.cs`, `ReportTests.cs`, `ClinicalStaffTests.cs` e `SurveillanceDigestTests.cs`
