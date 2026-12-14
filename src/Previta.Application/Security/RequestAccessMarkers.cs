namespace Previta.Application.Security;

#pragma warning disable CA1040 // Interfaces marcadoras: declaram a política de acesso do pedido.

/// <summary>
/// Pedido sem autenticação (login, refresh, resolução do contexto do pedido). Declaração explícita:
/// um pedido sem esta marca, sem <see cref="IRequireAuthenticatedUser"/> e sem autorizador é recusado
/// pelo pipeline (fail closed).
/// </summary>
public interface IAllowAnonymous;

/// <summary>Pedido sobre os dados do próprio utilizador: basta estar autenticado.</summary>
public interface IRequireAuthenticatedUser;

#pragma warning restore CA1040
