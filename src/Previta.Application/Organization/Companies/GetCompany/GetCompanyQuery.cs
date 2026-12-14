using Previta.Application.Abstractions.Messaging;

namespace Previta.Application.Organization.Companies.GetCompany;

/// <summary>Obter uma empresa do tenant activo, dentro do âmbito da membership.</summary>
public sealed record GetCompanyQuery(Guid CompanyId) : IQuery<CompanyDto>;
