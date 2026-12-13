# ADR-022: Recuperação de password por código OTP enviado por email

- Estado: Aceite (dono do produto, 13/12/2026: "recuperação de password por OTP, SMTP configurado no .env")
- Data: 2026-12-13

## Contexto

Os utilizadores são criados com uma password inicial definida por um administrador e não havia forma de a recuperar. O frontend precisa de um fluxo de "esqueci-me da password" antes de começar a integração. O dono do produto pediu um código OTP por email, com o servidor SMTP configurado por variáveis de ambiente.

## Decisão

- Três endpoints anónimos em `/api/v1/auth/password`: `forgot` (envia o código), `verify-code` (troca o código por um token de redefinição) e `reset` (grava a nova password). O passo intermédio permite ao frontend validar o código num ecrã próprio antes de pedir a nova password.
- Agregado `PasswordResetChallenge` (tabela `identity.password_reset_challenges`). Código de 6 algarismos com RNG criptográfico; guarda-se só SHA-256(id do pedido + código). Token de redefinição opaco de 256 bits, guardado como SHA-256, uso único.
- Limites (configuráveis em `Auth:PasswordReset`): código válido 10 min, 5 tentativas erradas por código, token válido 15 min, intervalo mínimo de 60 s entre emails para a mesma conta. Um pedido novo anula os anteriores. Rate limiting próprio por IP (`RateLimiting:PasswordResetPermitPerMinute`, 5 por minuto).
- Sem enumeração de contas: `forgot` responde sempre 202 com o mesmo corpo; código errado e email sem conta dão o mesmo erro (`AUTH.PASSWORD_RESET.INVALID_CODE`). O email é posto numa fila e enviado em segundo plano, para que o tempo de resposta não dependa do SMTP.
- Ao gravar a nova password: a conta é desbloqueada, todas as sessões terminam (motivo `PasswordReset`) e é enviado um email "a sua password foi alterada".
- Email por SMTP com MailKit (`Email:Smtp:*`, credenciais só em variáveis de ambiente / cofre). Sem `Email:Smtp:Host`, os emails não são enviados e o log regista só o tipo e o destinatário mascarado. Em desenvolvimento, o Compose traz o Mailpit como caixa de correio local.
- Templates HTML + texto embutidos na Infrastructure, com um layout comum (`Email/Templates/_layout.html`) e marcadores `{{chave}}` codificados em HTML. Novos emails (boas-vindas, convites) reutilizam o mesmo layout.
- Auditoria de cada passo (`auth.password_reset.requested`, `.code_verified`, `.completed`), sem o código.

## Alternativas rejeitadas

- Link mágico com token no URL: o dono pediu OTP; o link também exige saber o URL do frontend e fica em históricos e proxies.
- Gravar a nova password no mesmo pedido do código (dois passos): mais simples, mas o frontend só saberia que o código está errado depois de o utilizador escrever a password nova.
- `System.Net.Mail.SmtpClient`: obsoleto e sem suporte adequado a TLS moderno.

## Consequências

- A fila é em memória: um email ainda não enviado perde-se se a API reiniciar (o utilizador pede outro código). Quando existir a outbox transaccional no Worker, o envio passa para lá.
- O gateway de notificações Provision (ADR-018, PR #2) pode tornar-se outro transporte (`IEmailTransport`) sem mudar os casos de uso nem os templates.
- Com 6 algarismos o espaço de códigos é pequeno: a protecção depende do limite de tentativas, da validade curta e do rate limiting. Não baixar esses limites.
