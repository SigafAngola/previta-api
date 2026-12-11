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
