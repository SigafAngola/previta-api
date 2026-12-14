using Previta.Domain.Common;

namespace Previta.Domain.Organization.Companies;

/// <summary>Uma empresa cliente foi registada num tenant.</summary>
public sealed record CompanyRegistered(Guid CompanyId, Guid TenantId) : DomainEvent;

/// <summary>A empresa deixou de ser cliente activa do tenant.</summary>
public sealed record CompanyDeactivated(Guid CompanyId, Guid TenantId) : DomainEvent;

/// <summary>A empresa voltou a ser cliente activa do tenant.</summary>
public sealed record CompanyActivated(Guid CompanyId, Guid TenantId) : DomainEvent;
