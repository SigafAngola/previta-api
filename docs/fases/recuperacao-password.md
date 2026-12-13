# Recuperação de password por OTP (email)

Pedido do dono do produto em 13/12/2026. Decisões em [ADR-022](../adr/0022-recuperacao-de-password-por-otp.md).

## Fluxo para o frontend

Todos os endpoints são anónimos (sem `Authorization`) e têm rate limiting por IP (5 por minuto por omissão).

| Passo | Pedido | Resposta |
| --- | --- | --- |
| 1. Pedir código | `POST /api/v1/auth/password/forgot` `{ "email" }` | Sempre `202` `{ "codeLength": 6, "codeExpiresInSeconds": 600 }`, exista ou não a conta |
| 2. Confirmar código | `POST /api/v1/auth/password/verify-code` `{ "email", "code" }` | `200` `{ "resetToken", "expiresAt" }` ou `400` `AUTH.PASSWORD_RESET.INVALID_CODE` |
| 3. Nova password | `POST /api/v1/auth/password/reset` `{ "resetToken", "newPassword" }` | `204`, ou `400` `VALIDATION.FAILED` (password com menos de 12 caracteres) ou `AUTH.PASSWORD_RESET.INVALID_TOKEN` |

Notas de ecrã:

- Depois do passo 1, mostrar sempre "Se o email tiver conta, enviámos um código", sem dizer se a conta existe.
- O botão "Reenviar código" deve esperar 60 s; antes disso a API responde 202 mas não envia outro email. Cada código novo anula o anterior.
- Ao fim de 5 códigos errados, o pedido fica inválido: o utilizador tem de pedir outro código.
- Uma password nova recusada por validação não gasta o token: o utilizador pode corrigir e tentar de novo dentro dos 15 minutos.
- Depois do passo 3, todas as sessões do utilizador terminam (os refresh tokens deixam de servir) e é enviado um email de aviso. Levar o utilizador ao login.

## Configuração de email

| Variável (`.env` do Compose) | Configuração da API | Por omissão |
| --- | --- | --- |
| `SMTP_HOST` | `Email__Smtp__Host` | vazio: no Compose usa o Mailpit; fora do Compose não envia (só log) |
| `SMTP_PORT` | `Email__Smtp__Port` | 1025 no Compose (Mailpit); use 587 ou 465 no servidor real |
| `SMTP_USERNAME`, `SMTP_PASSWORD` | `Email__Smtp__Username`, `Email__Smtp__Password` | vazio = sem autenticação |
| `SMTP_SECURITY` | `Email__Smtp__Security` | `Auto` (465 = SSL, outros = STARTTLS se disponível) |
| `EMAIL_FROM_ADDRESS`, `EMAIL_FROM_NAME` | `Email__FromAddress`, `Email__FromName` | `nao-responder@previta.local`, `PREVITA` |
| `APP_URL`, `SUPPORT_EMAIL` | `Email__AppUrl`, `Email__SupportEmail` | vazio (não aparecem no rodapé) |

Em desenvolvimento, os emails ficam no Mailpit: http://localhost:8025.

Prazos e limites em `Auth:PasswordReset` (`CodeLength`, `CodeLifetime`, `MaxCodeAttempts`, `ResetTokenLifetime`, `ResendCooldown`) e `RateLimiting:PasswordResetPermitPerMinute`.

## Templates

`src/Previta.Infrastructure/Email/Templates/`: `_layout.html` (cabeçalho, rodapé, estilos inline compatíveis com Outlook e Gmail) e, por email, um `.html` com o conteúdo e um `.txt` com a versão em texto. Marcadores `{{chave}}` são codificados em HTML; os terminados em `Html` entram sem codificação e só podem vir do código.

| Template | Quando |
| --- | --- |
| `password-reset-code` | Passo 1 |
| `password-changed` | Passo 3 |
