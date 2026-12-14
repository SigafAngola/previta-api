using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;

namespace Previta.Application.Identity.AddMember;

/// <summary>Adicionar um membro ao tenant activo, com papéis e âmbito de empresas opcional.</summary>
public sealed record AddMemberCommand(
    string? Email,
    string? DisplayName,
    string? InitialPassword,
    IReadOnlyList<string>? Roles,
    IReadOnlyList<Guid>? CompanyScope) : ICommand<MemberView>, IMemberRegistration, IAuditedRequest
{
    string IAuditedRequest.AuditAction => MemberEnrollment.AuditAction;
}
