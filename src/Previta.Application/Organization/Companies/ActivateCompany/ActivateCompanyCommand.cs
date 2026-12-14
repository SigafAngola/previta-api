using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;

namespace Previta.Application.Organization.Companies.ActivateCompany;

/// <summary>Reactivar uma empresa do tenant activo. <see cref="ExpectedVersion"/> vem do If-Match (opcional).</summary>
public sealed record ActivateCompanyCommand(Guid CompanyId, long? ExpectedVersion) : ICommand<CompanyDto>, IAuditedRequest
{
    public const string AuditAction = "org.company_activate";

    string IAuditedRequest.AuditAction => AuditAction;
}
