# ADR-023: Referência de erro para suporte

- Estado: Aceite (dono do produto, 13/12/2026)
- Data: 2026-12-13

## Contexto

Cada resposta de erro traz um `traceId`, que o frontend mostra como "Referência". Até aqui só ficava nos logs, a que o administrador de uma organização não tem acesso. O dono do produto quer que o ADMIN consiga seguir essa referência para dar assistência aos seus utilizadores.

## Decisão

1. **Registo por resposta de erro.** O `ErrorReportMiddleware`, antes do tratador de excepções (para apanhar também os 500), envia `RecordErrorCommand` pelo mediador sempre que a resposta é um ProblemDetails. Fica em `ops.error_reports`: referência, hora, estado HTTP, `code`, a mensagem que o utilizador viu (e os nomes dos campos inválidos, nunca os valores), método e caminho sem query string. Nunca o corpo, passwords ou tokens.
2. **A quem pertence.** À organização activa do pedido. Sem organização (ex.: login), ao utilizador a quem o pedido diz respeito: o da sessão, o do token, ou o que a auditoria identificou (login falhado de um email existente), com a razão interna da auditoria (ex.: "password errada", "conta bloqueada"). Erros sem organização nem utilizador (ex.: login de um email sem conta, nota "email sem conta") guardam-se como **anónimos** (migration `ErrorReportsAnonymous`, a pedido do dono do produto: "deve aparecer todos os erros do sistema").
3. **Quem vê.** O ADMIN (`org.support.read`) vê os erros da sua organização, os erros sem organização dos seus membros e os erros anónimos: `GET /support/errors/{referência}` e `GET /support/errors` (paginado, pesquisa por referência, código, caminho e email). A regra está no repositório e, em profundidade, nas políticas RLS da tabela. A aplicação só tem SELECT e INSERT.
4. **Falhas no registo** ficam no log e nunca alteram a resposta original.

## Consequências

- Um login falhado de um membro fica visível ao ADMIN de cada organização a que esse utilizador pertence. É a informação de que precisa para o ajudar (conta bloqueada ou password errada).
- Os erros anónimos são vistos pelo ADMIN de qualquer organização. Só têm referência, hora, código, mensagem genérica, método e caminho, nunca o email tentado nem dados de outra organização. Os erros de outra organização continuam invisíveis.
- A tabela cresce com os erros, agora também com pedidos anónimos (ex.: varrimentos de rotas). Uma rotina de retenção (por exemplo 90 dias) entra com o Worker de manutenção.
