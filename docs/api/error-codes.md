# Catálogo de códigos de erro

Todas as respostas de erro são `application/problem+json` (RFC 9457) com `type`, `title`, `status`, `code`, `traceId` e `correlationId`. Erros de validação trazem também `errors` por campo. Os códigos são estáveis: clientes devem decidir pelo `code`, nunca pelo `title`.

| Código | HTTP | Significado |
| --- | --- | --- |
| `VALIDATION.FAILED` | 400 | Um ou mais campos são inválidos (ver `errors`) |
| `REQUEST.MALFORMED` | 400 | Corpo do pedido ilegível ou tipo errado |
| `REQUEST.INVALID` | 400 | Pedido inválido sem código específico |
| `AUTH.UNAUTHENTICATED` | 401 | Sem autenticação válida (Fase 3) |
| `AUTH.FORBIDDEN` | 403 | Autenticado mas sem permissão (Fase 3) |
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
