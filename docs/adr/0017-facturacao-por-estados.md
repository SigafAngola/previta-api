# ADR-017: Facturação por estados, sem preços

- Estado: Aceite (dono do produto, 11/12/2026)
- Data: 2026-12-11

## Contexto

A facturação fiscal é feita fora da plataforma.

## Decisão

A PREVITA não modela preços, custos nem cálculo de valores. Regista subscrições e facturas com estado (Emitida, Paga, Não paga, Expirada, Anulada), exige a factura anexada em cada pagamento (sem anexo: 422 `PLATFORM.PAYMENT.INVOICE_REQUIRED`) e gera boletins de cobrança em PDF.

## Alternativas rejeitadas

Motor de preços e planos com valores; emissão de facturas fiscais na plataforma.

## Consequências

Estados mudam por acção registada ou por data (job diário), sempre auditados. Suspensão nunca apaga dados nem bloqueia continuidade clínica.
