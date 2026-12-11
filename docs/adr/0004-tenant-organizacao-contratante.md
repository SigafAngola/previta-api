# ADR-004: Tenant = organização contratante

- Estado: Aceite (dono do produto, 11/12/2026)
- Data: 2026-12-11

## Contexto

É preciso distinguir Tenant de Company e de HealthcareProvider.

## Decisão

O tenant é a organização que contrata a PREVITA (prestador SHST ou empresa com serviço interno). Company e HealthcareProvider vivem dentro do tenant. O RH da empresa cliente entra por membership com âmbito limitado à sua Company.

## Alternativas rejeitadas

Empresa como tenant com partilha cruzada entre tenants.

## Consequências

Uma empresa com dois prestadores aparece em dois tenants, sem partilha no MVP.
