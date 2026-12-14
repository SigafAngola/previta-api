using Previta.Application.Abstractions.Messaging;
using Previta.Application.Platform.Tenants;
using Previta.Application.Security;

namespace Previta.Application.Organization.Profile.GetOrganization;

/// <summary>A organização (tenant) activa. Qualquer membro a pode ver.</summary>
public sealed record GetOrganizationQuery : IQuery<TenantDto>, IRequireAuthenticatedUser;
