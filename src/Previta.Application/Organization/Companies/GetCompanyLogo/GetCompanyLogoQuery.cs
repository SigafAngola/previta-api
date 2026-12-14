using Previta.Application.Abstractions.Messaging;

namespace Previta.Application.Organization.Companies.GetCompanyLogo;

/// <summary>Logotipo de uma empresa do tenant activo, dentro do âmbito da membership.</summary>
public sealed record GetCompanyLogoQuery(Guid CompanyId) : IQuery<CompanyLogoFile>;
