using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;

namespace Previta.Application.Organization.Companies.DeactivateCompany;

/// <summary>Desactivar uma empresa do tenant activo. <see cref="ExpectedVersion"/> vem do If-Match (opcional).</summary>
public sealed record DeactivateCompanyCommand(Guid CompanyId, long? ExpectedVersion) : ICommand<CompanyDto>, IAuditedRequest
{
    public const string AuditAction = "org.company_deactivate";

    string IAuditedRequest.AuditAction => AuditAction;
}
