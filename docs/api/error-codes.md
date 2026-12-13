# Catálogo de códigos de erro

Todas as respostas de erro são `application/problem+json` (RFC 9457) com `type`, `title`, `status`, `code`, `traceId` e `correlationId`. Erros de validação trazem também `errors` por campo. Os códigos são estáveis: clientes devem decidir pelo `code`, nunca pelo `title`.

| Código | HTTP | Significado |
| --- | --- | --- |
| `VALIDATION.FAILED` | 400 | Um ou mais campos são inválidos (ver `errors`) |
| `REQUEST.MALFORMED` | 400 | Corpo do pedido ilegível ou tipo errado |
| `REQUEST.INVALID` | 400 | Pedido inválido sem código específico |
| `AUTH.UNAUTHENTICATED` | 401 | Sem autenticação válida |
| `AUTH.INVALID_CREDENTIALS` | 401 | Email ou password errados, conta bloqueada ou inexistente (resposta única) |
| `AUTH.INVALID_REFRESH_TOKEN` | 401 | Refresh token inválido, expirado, já usado ou de sessão revogada |
| `AUTH.INVALID_TOKEN` | 401 | Access token sem `sub` ou `sid` válidos |
| `AUTH.SESSION_REVOKED` | 401 | A sessão do access token foi terminada |
| `AUTH.PASSWORD_RESET.INVALID_CODE` | 400 | Código de recuperação errado, expirado, já usado, com tentativas esgotadas ou email sem conta (resposta única) |
| `AUTH.PASSWORD_RESET.INVALID_TOKEN` | 400 | Token de redefinição inválido, expirado ou já usado: recomeçar em `/auth/password/forgot` |
| `AUTH.FORBIDDEN` | 403 | Autenticado mas sem permissão |
| `TENANT.REQUIRED` | 403 | A operação exige tenant activo (use `X-Tenant-Id` com várias memberships) |
| `TENANT.NOT_MEMBER` | 403 | `X-Tenant-Id` de um tenant onde o utilizador não tem membership activa |
| `TENANT.INACTIVE` | 403 | O tenant está suspenso |
| `REQUEST.RATE_LIMITED` | 429 | Demasiados pedidos de login, refresh ou recuperação de password |
| `PAGING.INVALID_PAGE` | 400 | `page` menor que 1 |
| `PAGING.INVALID_PAGE_SIZE` | 400 | `pageSize` fora de 1 a 100 |
| `PAGING.INVALID_SORT` | 400 | `sort` com campo fora da allow-list |
| `PAGING.SEARCH_TOO_LONG` | 400 | `q` com mais de 100 caracteres |
| `FILTER.INVALID` | 400 | Valor inválido num filtro (ex.: `status`) |
| `IDENTITY.USER.EMAIL_INVALID` | 400 | Email inválido |
| `IDENTITY.USER.DISPLAY_NAME_INVALID` | 400 | Nome inválido |
| `IDENTITY.MEMBERSHIP.UNKNOWN_ROLE` | 400 | Papel inexistente ou de plataforma numa membership |
| `IDENTITY.MEMBERSHIP.ROLES_REQUIRED` | 400 | Membership sem papéis |
| `IDENTITY.MEMBERSHIP.EXISTS` | 409 | O utilizador já é membro do tenant |
| `IDENTITY.SESSION.NOT_FOUND` | 404 | Sessão inexistente ou de outro utilizador |
| `ORG.COMPANY.NAME_INVALID` | 400 | Nome da empresa inválido |
| `ORG.COMPANY.TAX_NUMBER_INVALID` | 400 | NIF fora do formato aceite |
| `ORG.COMPANY.TAX_NUMBER_TAKEN` | 409 | NIF já registado neste tenant |
| `ORG.COMPANY.NOT_FOUND` | 404 | Empresa inexistente, de outro tenant ou fora do âmbito |
| `ORG.COMPANY.EMAIL_INVALID` | 400 | Email de contacto da empresa inválido |
| `ORG.COMPANY.PHONE_INVALID` | 400 | Telefone em falta ou com caracteres inválidos |
| `ORG.COMPANY.ADDRESS_INVALID` | 400 | Morada com mais de 300 caracteres |
| `ORG.COMPANY.CONTACT_NAME_INVALID` | 400 | Responsável com mais de 150 caracteres |
| `ORG.COMPANY.LOGO_REQUIRED` | 400 | Registo sem logotipo |
| `ORG.COMPANY.LOGO_INVALID` | 400 | Logotipo que não é PNG, JPEG ou WebP, ou com mais de 1 MB |
| `ORG.COMPANY.LOGO_NOT_FOUND` | 404 | Empresa sem logotipo |
| `PLATFORM.BILLING.PRICING_NOT_CONFIGURED` | 422 | Ainda não há tabela de preços: não é possível registar empresas |
| `PLATFORM.BILLING.ADHESION_FEE_INVALID` | 400 | Adesão anual não positiva ou com mais de 2 casas decimais |
| `PLATFORM.BILLING.PRICE_PER_EMPLOYEE_INVALID` | 400 | Valor por colaborador negativo ou com mais de 2 casas decimais |
| `PLATFORM.BILLING.NOTES_INVALID` | 400 | Notas da tabela de preços com mais de 500 caracteres |
| `PLATFORM.BILLING.SUBSCRIPTION_NOT_FOUND` | 404 | Empresa sem adesão activa |
| `PLATFORM.BILLING.SUBSCRIPTION_NOT_ACTIVE` | 422 | Adesão expirada ou anulada |
| `PLATFORM.BILLING.EMPLOYEE_LIMIT_INVALID` | 400 | Limite de colaboradores fora de 1 a 1 000 000 |
| `PLATFORM.BILLING.EXTENSION_PERIODS_INVALID` | 400 | Mensal fora de 1 a 12 meses ou semanal fora de 1 a 52 semanas |
| `PLATFORM.BILLING.EXTENSION_BEYOND_PERIOD` | 422 | O acréscimo passaria do fim da adesão anual |
| `PLATFORM.BILLING.EMPLOYEE_LIMIT_REACHED` | 422 | Registo de colaborador acima do limite contratado (Fase 4) |
| `SUPPORT.TICKET.SUBJECT_INVALID` | 400 | Assunto vazio ou com mais de 200 caracteres |
| `SUPPORT.TICKET.BODY_INVALID` | 400 | Mensagem vazia ou com mais de 10 000 caracteres |
| `SUPPORT.TICKET.NOT_FOUND` | 404 | Ticket inexistente ou que o utilizador não pode ver |
| `SUPPORT.TICKET.INTERNAL_NOTE_FORBIDDEN` | 403 | Requerente a tentar escrever nota interna |
| `SUPPORT.TICKET.CLOSED` | 409 | Ticket fechado não aceita alterações |
| `SUPPORT.TICKET.INVALID_TRANSITION` | 409 | Mudança de estado não permitida a quem pede |
| `SUPPORT.TICKET.SAME_STATUS` | 409 | O ticket já está nesse estado |
| `RESOURCE.CONCURRENCY_CONFLICT` | 409 | Outra pessoa alterou o recurso entretanto |
| `RESOURCE.NOT_FOUND` | 404 | Rota inexistente |
| `REQUEST.METHOD_NOT_ALLOWED` | 405 | Método não suportado na rota |
| `REQUEST.UNSUPPORTED_MEDIA_TYPE` | 415 | Content-Type não suportado |
| `SERVER.UNEXPECTED` | 500 | Erro inesperado; detalhe só no log, pelo `traceId` |
| `PLATFORM.TENANT.NAME_INVALID` | 400 | Nome do tenant vazio ou longo demais |
| `PLATFORM.TENANT.CODE_INVALID` | 400 | Código do tenant fora do formato |
| `PLATFORM.TENANT.NOT_FOUND` | 404 | Tenant não existe |
| `PLATFORM.TENANT.CODE_TAKEN` | 409 | Já existe um tenant com este código |
| `PLATFORM.TENANT.ALREADY_SUSPENDED` | 409 | Tenant já suspenso |
| `PLATFORM.TENANT.NOT_SUSPENDED` | 409 | Tenant não está suspenso |
| `PLATFORM.PAYMENT.INVOICE_REQUIRED` | 422 | Pagamento sem factura anexada (reservado, ADR-017) |
