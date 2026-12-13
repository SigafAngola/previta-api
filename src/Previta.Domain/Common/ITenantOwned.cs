namespace Previta.Domain.Common;

/// <summary>
/// Dados que pertencem a um tenant. O TenantId vem sempre do TenantContext autenticado, nunca do payload,
/// e não muda depois da criação.
/// </summary>
public interface ITenantOwned
{
    Guid TenantId { get; }
}
