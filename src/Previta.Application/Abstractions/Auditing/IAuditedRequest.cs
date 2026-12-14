namespace Previta.Application.Abstractions.Auditing;

/// <summary>
/// Pedido cujas recusas de autorização ficam no trilho de auditoria com esta acção
/// (ex.: <c>platform.tenant_create</c>). O sucesso é auditado pelo próprio caso de uso, que conhece o recurso.
/// </summary>
public interface IAuditedRequest
{
    string AuditAction { get; }
}
