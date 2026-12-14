using Previta.Application.Abstractions.Messaging;

namespace Previta.Application.Identity.GetMember;

/// <summary>Um membro do tenant activo, pelo identificador da membership.</summary>
public sealed record GetMemberQuery(Guid MembershipId) : IQuery<MemberView>;
