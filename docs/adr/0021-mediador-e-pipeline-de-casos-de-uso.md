# ADR-021: Mediador próprio e pipeline de casos de uso

- Estado: Aceite (dono do produto, 13/12/2026)
- Data: 2026-12-13
- Altera: [ADR-013](0013-dependencias-minimas.md) (deixa de valer "casos de uso invocados directamente")

## Contexto

Até aqui os endpoints recebiam os handlers por injecção e cada handler repetia autorização, auditoria de recusas e validação de entrada. Alguns handlers agrupavam vários casos de uso (`SessionHandlers`, `CompanyHandlers`), e o middleware do contexto do pedido usava repositórios e agregados directamente a partir da Api. Isto viola a responsabilidade única (SRP) e deixa a ordem autorização → validação depender da disciplina de cada autor.

## Decisão

1. **Mediador próprio em `Previta.Application`** (`ISender`, `IRequest<T>`, `ICommand<T>`, `IQuery<T>`, `IRequestHandler<TRequest, T>`, `IPipelineBehavior<TRequest, T>`). Cerca de 100 linhas, sem pacote novo. Os adaptadores de entrada (endpoints, middleware, futuros jobs do Worker) só conhecem o `ISender` e os contratos (pedidos e DTOs).
2. **Um pedido, um handler.** Cada caso de uso tem a sua pasta com o pedido (`record` imutável), o validador, o autorizador e o handler. Os handlers são `internal sealed`.
3. **Pipeline fixo**, por esta ordem: `TelemetryBehavior` (span e métrica `previta.use_case.duration`) → `AuthorizationBehavior` → `ValidationBehavior` → handler. A autorização corre antes da validação para não dar detalhes a quem não tem acesso.
4. **Política de acesso declarada e fail closed.** Cada pedido tem um ou mais `IAuthorizer<T>`, ou implementa `IRequireAuthenticatedUser` (dados do próprio utilizador), ou `IAllowAnonymous` (login, refresh, resolução do contexto). Um pedido sem nenhuma das três é recusado com excepção. Recusas de pedidos `IAuditedRequest` ficam no trilho de auditoria. O ABAC sobre um recurso concreto (empresa fora do âmbito) continua no handler, que é quem carrega o recurso.
5. **Eventos de domínio.** Os agregados registam eventos (`TenantRegistered`, `CompanyRegistered`, `UserRegistered`, `MembershipGranted`). A unidade de trabalho publica-os pelo mediador (`IDomainEventPublisher` → `IDomainEventConsumer<T>`) antes de gravar, na mesma transacção. Efeitos externos continuam a ir pela outbox (ADR-008).
6. **Portas explícitas.** Portas de saída por módulo em `<Módulo>.Ports` (repositórios, hash de passwords, emissão de tokens, notificações) e transversais em `Abstractions` (unidade de trabalho, auditoria, mensagens).

## Alternativas rejeitadas

- **MediatR**: passou a ter licença comercial e traz mais do que precisamos (notificações paralelas, streams). O ADR-013 pede dependências mínimas.
- **Manter os handlers injectados nos endpoints**: obriga cada handler a repetir autorização e validação, e não há forma central de garantir a ordem.
- **Decorators por handler (Scrutor)**: pacote extra e registo menos legível que um pipeline genérico.

## Consequências

- Regras verificadas em `tests/Previta.ArchitectureTests/HexagonalRulesTests.cs`: um handler por pedido, política de acesso declarada, pedidos imutáveis e classificados como comando ou consulta, handlers e autorizadores internos e selados, portas de saída em `Ports`/`Abstractions`, Api sem portas de saída nem agregados.
- Novo caso de uso = pasta com pedido, handler e (quase sempre) autorizador e validador. Não é preciso registar nada à mão: `AddApplication` encontra handlers, autorizadores, validadores e consumidores de eventos.
- A resolução por tipo de pedido é feita uma vez e guardada em cache; o custo por pedido é o de resolver serviços no scope.
