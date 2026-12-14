using Previta.Domain.Common;

namespace Previta.Domain.Organization.Workers;

/// <summary>Um trabalhador foi admitido numa empresa cliente.</summary>
public sealed record WorkerAdmitted(Guid WorkerId, Guid TenantId, Guid CompanyId) : DomainEvent;

/// <summary>O trabalhador deixou de estar activo na empresa.</summary>
public sealed record WorkerDeactivated(Guid WorkerId, Guid TenantId, Guid CompanyId) : DomainEvent;

/// <summary>O trabalhador voltou a estar activo na empresa.</summary>
public sealed record WorkerActivated(Guid WorkerId, Guid TenantId, Guid CompanyId) : DomainEvent;
