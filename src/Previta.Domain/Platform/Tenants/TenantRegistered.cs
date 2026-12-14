using Previta.Domain.Common;

namespace Previta.Domain.Platform.Tenants;

/// <summary>Um novo tenant (organização contratante) foi registado na plataforma.</summary>
public sealed record TenantRegistered(Guid TenantId, string Code) : DomainEvent;

/// <summary>O tenant foi suspenso: os seus membros deixam de conseguir trabalhar nele.</summary>
public sealed record TenantSuspended(Guid TenantId) : DomainEvent;

/// <summary>O tenant suspenso voltou a ficar activo.</summary>
public sealed record TenantReactivated(Guid TenantId) : DomainEvent;
