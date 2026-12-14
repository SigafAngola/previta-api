using Previta.Application.Abstractions.Messaging;
using Previta.Application.Platform.Billing;

namespace Previta.Application.Organization.Companies.GetCompanySubscription;

/// <summary>Adesão da empresa (valores e cobranças), vista por quem gere empresas no tenant.</summary>
public sealed record GetCompanySubscriptionQuery(Guid CompanyId) : IQuery<SubscriptionDto>;
