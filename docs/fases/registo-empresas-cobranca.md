# Registo de empresas, limite de colaboradores e adesão anual

Pedido do dono do produto em 13/12/2026. Decisões em [ADR-017 (revisto)](../adr/0017-facturacao-por-estados.md).

## Regra de cobrança

- Quem paga é a **empresa cliente** registada dentro de um tenant.
- Adesão ao sistema por **1 ano**: valor da tabela de preços (referência: **200 000 Kz**).
- Mais **valor por colaborador** × número de colaboradores contratado (o limite).
- Os valores vivem na tabela de preços (com histórico), definida pela equipa PREVITA. Mudar a tabela não altera adesões já emitidas.
- O valor por colaborador pode ser diferente em cada empresa: a adesão começa com o da tabela e a equipa PREVITA define o negociado.
- Colaboradores acrescentados: a equipa PREVITA escolhe **anual** (no pacote, até ao fim do período, cobra os meses que faltam), **mensal** (N meses × 1/12) ou **semanal** (N semanas × 1/52). Contam para o limite só enquanto estão válidos.

## Primeiro passo (equipa PREVITA)

Antes de registar a primeira empresa, defina a tabela de preços (sem ela, o registo devolve 422 `PLATFORM.BILLING.PRICING_NOT_CONFIGURED`):

```http
POST /api/v1/platform/billing/prices
{ "annualAdhesionFee": 200000, "pricePerEmployee": <valor por colaborador>, "notes": "Tabela 2027" }
```

`effectiveFrom` é opcional (por omissão, já).

## Endpoints

| Quem | Pedido | Para quê |
| --- | --- | --- |
| Admin do tenant | `POST /api/v1/companies` (multipart/form-data) | Regista a empresa: `name`, `taxNumber` (NIF), `email`, `phone`, `address`, `contactName`, `employeeLimit`, `logo` (ficheiro PNG/JPEG/WebP até 1 MB, obrigatório). Emite a adesão e envia o email de boas-vindas à empresa |
| Membros com leitura | `GET /api/v1/companies`, `GET /api/v1/companies/{id}` | Inclui `employeeLimit` e `logoUrl` |
| Membros com leitura | `GET /api/v1/companies/{id}/logo` | Imagem do logotipo (pedido autenticado; no frontend, carregar com `fetch` e `URL.createObjectURL`) |
| Admin do tenant | `GET /api/v1/companies/{id}/subscription` | Adesão: limite, período, valores, cobranças e total por pagar |
| Equipa PREVITA | `GET /api/v1/platform/billing/prices/current`, `GET /api/v1/platform/billing/prices` | Tabela em vigor e histórico |
| Equipa PREVITA | `GET /api/v1/platform/billing/subscriptions?tenantId=&companyId=&status=&hasOutstanding=` | Todas as adesões, com filtros e paginação |
| Equipa PREVITA | `GET /api/v1/platform/companies/{companyId}/subscription` | Adesão de uma empresa |
| Equipa PREVITA | `POST /api/v1/platform/companies/{companyId}/additional-employees` `{ "quantity", "period": "Annual" \| "Monthly" \| "Weekly", "periods", "reason" }` | Acrescenta colaboradores pelo tempo escolhido, cobra esse tempo e audita o motivo |
| Equipa PREVITA | `PUT /api/v1/platform/companies/{companyId}/price-per-employee` `{ "pricePerEmployee", "reason" }` | Valor por colaborador negociado com a empresa |

Na adesão, `employeeLimit` é o limite em vigor hoje e `baseEmployeeLimit` o contratado no registo. Cada acréscimo aparece em `charges` com `period`, `periods` e `validUntil`.

Exemplo de registo (frontend):

```js
const form = new FormData();
form.append("name", "Empresa X");
form.append("taxNumber", "5417000001");
form.append("email", "rh@empresax.ao");
form.append("phone", "+244 923 000 000");
form.append("employeeLimit", "120");
form.append("logo", fileInput.files[0]);
await fetch("/api/v1/companies", { method: "POST", headers: { Authorization: `Bearer ${token}` }, body: form });
```

## Emails de boas-vindas

Usam o mesmo layout e a mesma fila SMTP da recuperação de password ([recuperacao-password.md](recuperacao-password.md)).

| Email | Quando | Para quem | Conteúdo |
| --- | --- | --- | --- |
| `company-welcome` | Registo de empresa | Email de contacto da empresa | Dados do registo (NIF, colaboradores, período) e resumo da adesão (adesão + colaboradores × valor = total) |
| `user-welcome` | Novo membro (conta nova ou acesso a mais um tenant) | O utilizador | Organização, email de acesso, perfil e como entrar. **Nunca inclui a password**: o administrador comunica-a por outro canal, ou o utilizador usa "Esqueci-me da password" |

Templates em `src/Previta.Infrastructure/Email/Templates/` (`.html` + `.txt`). O botão "Entrar" aparece quando `Email:AppUrl` está configurado.

## Empresas antigas

Empresas registadas antes desta versão ficam sem logotipo, contactos vazios e sem adesão (`employeeLimit` nulo).
Os dados de demonstração (`Seed:DemoData`) criam uma tabela de preços (200 000 Kz + 1 500 Kz por colaborador) e adesões para as empresas de demo.
