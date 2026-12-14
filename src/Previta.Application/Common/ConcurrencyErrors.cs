using Previta.Domain.Common;

namespace Previta.Application.Common;

/// <summary>Concorrência optimista (ADR-016): ETag na leitura, If-Match na alteração.</summary>
public static class ConcurrencyErrors
{
    /// <summary>O If-Match do pedido já não corresponde à versão gravada (412).</summary>
    public static readonly Error VersionMismatch =
        Error.PreconditionFailed("CONCURRENCY.VERSION_MISMATCH", "O recurso foi alterado entretanto. Volte a carregar e repita a alteração.");

    /// <summary>Outra alteração gravou primeiro, entre a leitura e a gravação (409).</summary>
    public static readonly Error Conflict =
        Error.Conflict("CONCURRENCY.CONFLICT", "O recurso foi alterado ao mesmo tempo por outro pedido. Repita a alteração.");

    /// <summary>Compara a versão esperada (If-Match) com a actual; sem If-Match não há verificação.</summary>
    public static bool Matches(long? expectedVersion, long currentVersion) =>
        expectedVersion is null || expectedVersion == currentVersion;
}
