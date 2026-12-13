# ADR-018: Gateway de notificações externo atrás de uma porta

- Estado: Proposto
- Data: 2026-12-11

## Contexto

O PREVITA precisa de enviar avisos (exames a vencer, convocatórias, alertas operacionais) por email, SMS, push, in-app e WhatsApp. O dono do produto já opera um gateway de notificações (Provision, `https://notification.provision.ao`, documentação em `/api-docs`) que trata filas, modelos, preferências e opt-out por canal. O documento mestre (secção 4) proíbe conteúdo clínico em notificações.

## Decisão

- Porta `INotificationSender` em `Previta.Application.Notifications` (enviar ou agendar, consultar estado, cancelar). Falhas chegam como `Result` com códigos estáveis `NOTIFICATIONS.*`; excepções só para cancelamento pedido por quem chama.
- Adaptador `ProvisionNotificationSender` em Infrastructure, com `IHttpClientFactory`. Autenticação pelo header `X-API-Key`. `ScheduledAt` futuro usa `POST /notifications/schedule` em UTC; caso contrário `POST /notifications/send`.
- Escolha por configuração: `Notifications:Provider` = `None` (por omissão, nada é enviado e devolve `NOTIFICATIONS.DISABLED`) ou `Provision`. Com `Provision`, a chave é validada no arranque.
- A chave nunca está no repositório: `dotnet user-secrets` em desenvolvimento (API e Worker partilham o `UserSecretsId`), variável `Notifications__Provision__ApiKey` nos outros ambientes.
- Sem novas tentativas automáticas no cliente HTTP: repetir um POST pode duplicar a mensagem. As novas tentativas serão do Worker, a partir do outbox (ADR-008), que guarda o id devolvido pelo gateway.
- Privacidade: logs só com canal, operação, código HTTP e id do gateway; nunca destinatário, conteúdo nem chave. O conteúdo deve ser neutro ("tem um exame agendado, consulte a plataforma"), de preferência por modelos revistos no gateway.

## Dependências novas (ADR-013)

`Microsoft.Extensions.Http` (IHttpClientFactory, gestão de ligações) e `Microsoft.Extensions.Options.ConfigurationExtensions` (options ligadas à configuração, com validação no arranque). Ambas da plataforma .NET.

## Alternativas rejeitadas

- Integrar directamente SendGrid/Twilio/WhatsApp: duplica o que o gateway já faz (filas, opt-out, webhooks).
- Polly/`Microsoft.Extensions.Http.Resilience` com retries: risco de mensagens duplicadas; o outbox resolve melhor.

## Consequências

- O PREVITA depende da disponibilidade do gateway; com o outbox, uma falha atrasa a notificação mas não a perde.
- Os webhooks de entrega ficam no gateway; o estado é consultado por `GetStatusAsync` quando for preciso.
- Em aberto: modelos (templates) a criar no gateway para cada aviso, e se o gateway recebe um identificador de tenant em `metadata`.
