# ADR-006: Autenticação própria com JWT e refresh rotation

- Estado: Proposto
- Data: 2026-12-11

## Contexto

O Documento Mestre exige JWT com refresh token rotation.

## Decisão

Access token JWT de 10 minutos, refresh opaco guardado em hash com rotação por família e detecção de reutilização, Argon2id para passwords, TOTP para MFA.

## Alternativas rejeitadas

Keycloak ou Entra ID já no MVP (pode vir como federação depois).

## Consequências

Responsabilidade própria pela segurança das credenciais.

## Implementação (Fase 3, 11/12/2026)

- Feito: login, refresh com rotação e detecção de reutilização (revoga a sessão e grava `auth.refresh_token_reuse` na auditoria), logout, logout-all, `me`, listagem e revogação de sessões; Argon2id (19 MiB, t=2, p=1); bloqueio após 5 falhas durante 15 min; resposta única para credenciais erradas, conta bloqueada ou inexistente; rate limit por IP em login e refresh.
- O JWT só leva `sub`, `sid` e `jti`. A sessão, o utilizador, a membership e as permissões são verificados na base de dados em cada pedido, por isso revogar uma sessão ou mudar papéis tem efeito imediato.
- Assinatura HS256 com chave de pelo menos 256 bits vinda de segredo do ambiente (`Auth:Jwt:SigningKey`). Migrar para chave assimétrica (ES256) quando houver outro serviço a validar tokens.
- Em falta: MFA TOTP e step-up, recuperação de password, convites por email, elevação just-in-time e break-glass. Ficam para a próxima iteração da Fase 3.
