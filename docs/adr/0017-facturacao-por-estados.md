# ADR-017: Cobrança por adesão anual, com preços configuráveis e estados

- Estado: Aceite (dono do produto, 11/12/2026); **revisto pelo dono do produto em 13/12/2026**
- Data: 2026-12-11, revisto em 2026-12-13

## Contexto

A primeira versão (11/12/2026) decidiu que a PREVITA não modelava preços: só estados, factura anexada obrigatória e
boletim de cobrança. Em 13/12/2026 o dono do produto definiu a regra de cobrança: **adesão ao sistema por 1 ano,
200 000 Kz, mais um valor variável por colaborador**, e pediu que a regra ficasse no sistema. Confirmou também que
quem paga a adesão é a **empresa cliente** (Company, dentro de um tenant), não o tenant.

A facturação fiscal continua fora da plataforma.

## Decisão

1. **Tabela de preços com versões** (`platform.billing_prices`): adesão anual e valor anual por colaborador, em AOA.
   Os valores são definidos pela equipa PREVITA na API (`POST /api/v1/platform/billing/prices`), nunca no código.
   O valor inicial de referência é 200 000 Kz de adesão; o valor por colaborador é definido pela PREVITA.
   Uma nova versão não altera adesões já emitidas.
2. **Adesão anual por empresa** (`platform.subscriptions`), emitida no registo da empresa com uma cópia dos preços em
   vigor: período de 12 meses (início + 1 ano − 1 dia) e duas cobranças, `Adhesion` (1 × adesão) e `Employees`
   (limite contratado × valor por colaborador). Total = adesão + colaboradores × valor.
3. **Valor por colaborador por empresa** (dono do produto, 13/12/2026: "o valor não é igual para todas as
   empresas"): a adesão copia o valor da tabela e a equipa PREVITA pode definir o valor negociado com cada empresa
   (`PUT /platform/companies/{id}/price-per-employee`, auditado). A cobrança dos colaboradores contratados ainda
   por pagar é recalculada; cobranças pagas e acréscimos já emitidos não mudam.
4. **Limite de colaboradores** definido no registo da empresa (número contratado). Só a equipa PREVITA acrescenta
   colaboradores (`platform.billing.manage`), escolhendo o tempo (dono do produto, 13/12/2026):
   - **Anual**: entram no pacote anual até ao fim do período; cobra os meses que faltam (mês começado conta inteiro)
     × valor anual / 12;
   - **Mensal**: N meses (1 a 12) × valor anual / 12;
   - **Semanal**: N semanas (1 a 52) × valor anual / 52.
   Cada acréscimo é uma cobrança `AdditionalEmployees` com data de fim; o limite em vigor é o contratado mais os
   acréscimos válidos nesse dia. Um acréscimo não passa do fim da adesão. O módulo de colaboradores (Fase 4) recusa
   registos acima do limite em vigor com 422 `PLATFORM.BILLING.EMPLOYEE_LIMIT_REACHED`.
5. **Mantém-se da versão anterior:** cobranças com estado (Por pagar, Paga, Expirada, Anulada); a factura fiscal é
   emitida fora da plataforma e anexá-la é obrigatório para registar um pagamento (sem anexo: 422
   `PLATFORM.PAYMENT.INVOICE_REQUIRED`); boletim de cobrança em PDF. O registo de pagamentos, o anexo da factura, o
   boletim em PDF e a renovação/expiração por job diário chegam com o módulo de documentos (object storage, ADR-010).
6. Sem registo de empresa enquanto não houver tabela de preços: 422 `PLATFORM.BILLING.PRICING_NOT_CONFIGURED`.

## Alternativas rejeitadas

- Valores fixos no código ou em `appsettings`: mudar o preço exigiria um deploy e não ficaria histórico.
- Cobrar ao tenant em vez da empresa: o dono do produto escolheu a empresa cliente (13/12/2026).
- Motor de planos e descontos: sem necessidade no MVP.
- Emissão de facturas fiscais na plataforma.

## Consequências

- As tabelas de cobrança ficam no schema `platform` sem RLS (relação PREVITA ↔ empresa, gerida pela equipa PREVITA);
  o acesso é decidido nos casos de uso. O logotipo da empresa fica em `org.company_logos` com RLS por tenant.
- Estados mudam por acção registada ou por data, sempre auditados. Suspensão nunca apaga dados nem bloqueia
  continuidade clínica.
- Valores arredondados a 2 casas por colaborador e período (ex.: 1 500 Kz × 3/52 = 86,54 Kz).
- Em aberto (dono do produto): se o boletim mostra valores ao administrador do tenant; o que acontece aos colaboradores
  registados acima do limite quando um acréscimo mensal ou semanal termina (Fase 4).
