# ADR-022: Papéis ADMIN, MANAGER e USER, registo público e limites de trabalhadores

- Estado: Aceite (dono do produto, 13/12/2026)
- Data: 2026-12-13
- Substitui: os papéis de plataforma e de tenant de [ADR-007](0007-autorizacao-rbac-abac.md) (o modelo RBAC + ABAC mantém-se)

## Contexto

Havia um `PLATFORM_SUPER_ADMIN` que criava organizações e o seu primeiro administrador, e onze papéis de tenant, a maioria ainda sem permissões. O dono do produto quer que cada organização se crie e se gira sozinha: quem a cria define tudo (empresas, quem tem acesso, quantos trabalhadores cada empresa pode ter), e os gestores trabalham só nas empresas que lhes foram atribuídas.

## Decisão

1. **Sem papéis de plataforma.** Saem `PLATFORM_SUPER_ADMIN`, `PLATFORM_SUPPORT`, `users.platform_role`, a permissão `platform.tenants.manage` e os endpoints `/platform/tenants/**`.
2. **Registo público** (`POST /auth/register`): cria a organização (código derivado do nome mais um sufixo aleatório), o utilizador, uma membership `ADMIN` e a sessão, numa só gravação. Email já registado: 409 `IDENTITY.USER.EMAIL_TAKEN`. Tem o limite de pedidos dos endpoints de autenticação. **Desligado por omissão:** só existe com `PUBLIC_REGISTRATION_ENABLED=true` (`Auth:PublicRegistrationEnabled`); sem isso a rota não é mapeada (404) e o frontend esconde o "Criar organização".
3. **Três papéis, um por membership:**
   - `ADMIN`: toda a organização, sem âmbito. Renomeia a organização, define limites, gere membros, empresas e trabalhadores, e consulta o suporte.
   - `MANAGER`: âmbito obrigatório. Gere membros, empresas e trabalhadores só dentro desse âmbito. Não cria ADMIN e não dá acesso a empresas fora do seu âmbito (403 `IDENTITY.MEMBERSHIP.SCOPE_OUTSIDE_OWN`). Membros fora do âmbito são-lhe invisíveis (404).
   - `USER`: leitura de empresas e trabalhadores, no âmbito se o tiver. Os papéis clínicos chegam com os respectivos módulos.
4. **Trabalhadores** (`org.workers`, com RLS): pertencem a uma empresa. A empresa guarda `max_workers` (null = sem limite) e `active_workers`. Admitir ou reactivar um trabalhador acima do limite responde 422 `ORG.COMPANY.WORKER_LIMIT_REACHED`; desactivar liberta a vaga. O contador muda na mesma transacção, protegido pela concorrência optimista da empresa.
5. **Arranque (seeder de produção):** o migrator só cria dados base. O `BOOTSTRAP_ADMIN_*` do `.env` fica administrador de plataforma (`PLATFORM_SUPER_ADMIN`), sem organização. Cada organização recebe o catálogo clínico base (15 exames complementares) quando é criada, pela área da plataforma ou pelo registo público; o migrator carrega-o também nas organizações que ainda não têm catálogo. Organizações, empresas, trabalhadores e preços não são semeados: criam-se na aplicação.
   *Revisto em 2026-12-15: antes, o migrator criava também uma primeira organização (`BOOTSTRAP_ORGANIZATION_NAME`) com o administrador como ADMIN.*
6. **Migração dos dados:** `TENANT_ADMIN` passa a `ADMIN` (sem âmbito), `COMPANY_ADMIN` com âmbito passa a `MANAGER`, e todos os outros a `USER`.

## Consequências

- Já não há uma equipa com acesso a todas as organizações. O suporte passa a ser feito pelo ADMIN de cada organização ([ADR-023](0023-referencia-de-erro-para-suporte.md)); operações de plataforma fazem-se na base de dados, com o utilizador dono do schema.
- Com o registo ligado, qualquer pessoa pode criar uma organização e ficar ADMIN dela. Por isso vem desligado: liga-se só quando o produto aceitar clientes em self-service, e de preferência com confirmação de email e protecção contra registos automáticos (captcha), que ainda não existem.
