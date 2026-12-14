using Previta.Domain.Common;

namespace Previta.Domain.Identity;

/// <summary>Uma conta de utilizador foi criada. Não transporta email nem nome (dados pessoais).</summary>
public sealed record UserRegistered(Guid UserId) : DomainEvent;

/// <summary>Um utilizador passou a ser membro de um tenant com os papéis indicados.</summary>
public sealed record MembershipGranted(Guid MembershipId, Guid TenantId, Guid UserId, IReadOnlyList<string> Roles) : DomainEvent;

/// <summary>Os papéis ou o âmbito de uma membership mudaram.</summary>
public sealed record MembershipAccessChanged(Guid MembershipId, Guid TenantId, Guid UserId, IReadOnlyList<string> Roles) : DomainEvent;

/// <summary>O utilizador deixou de ser membro do tenant.</summary>
public sealed record MembershipRevoked(Guid MembershipId, Guid TenantId, Guid UserId) : DomainEvent;

/// <summary>O utilizador mudou a sua password.</summary>
public sealed record UserPasswordChanged(Guid UserId) : DomainEvent;
