using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;

namespace Previta.Application.Organization.Companies.RenameCompany;

/// <summary>Mudar o nome de uma empresa do tenant activo. <see cref="ExpectedVersion"/> vem do If-Match (opcional).</summary>
public sealed record RenameCompanyCommand(Guid CompanyId, string? Name, long? ExpectedVersion) : ICommand<CompanyDto>, IAuditedRequest
{
    public const string AuditAction = "org.company_rename";

    string IAuditedRequest.AuditAction => AuditAction;
}
