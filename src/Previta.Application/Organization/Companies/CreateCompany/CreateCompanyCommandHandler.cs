using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Abstractions.Persistence;
using Previta.Application.Common;
using Previta.Application.Organization.Companies.Ports;
using Previta.Application.Platform.Billing;
using Previta.Application.Platform.Billing.Ports;
using Previta.Application.Security;
using Previta.Domain.Organization.Companies;
using Previta.Domain.Platform.Billing;

namespace Previta.Application.Organization.Companies.CreateCompany;

/// <summary>
/// Regista a empresa (inactiva até a licença ser aprovada), o logotipo e a adesão ao preço em vigor.
/// O email de boas-vindas segue quando a primeira licença activa a empresa (ver <see cref="CompanyWelcome"/>).
/// </summary>
internal sealed class CreateCompanyCommandHandler(
    ITenantContext context,
    ICompanyRepository companies,
    IBillingRepository billing,
    IAuditWriter audit,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<CreateCompanyCommand, CompanyDto>
{
    public async Task<UseCaseResult<CompanyDto>> HandleAsync(CreateCompanyCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (context.TenantId is not { } tenantId)
        {
            return AccessErrors.TenantRequired;
        }

        var registration = new CompanyRegistration(request.Name, request.TaxNumber, request.Email, request.Phone, request.Address, request.ContactName);
        var created = Company.Register(Guid.CreateVersion7(), tenantId, registration);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var company = created.Value;
        var logo = CompanyLogo.Create(company, request.Logo);
        if (logo.IsFailure)
        {
            return logo.Error;
        }

        var now = clock.GetUtcNow();
        var price = await billing.GetCurrentPriceAsync(now, cancellationToken);
        if (price is null)
        {
            return BillingErrors.PricingNotConfigured;
        }

        var subscription = Subscription.Start(Guid.CreateVersion7(), tenantId, company.Id, price, request.EmployeeLimit!.Value, DateOnly.FromDateTime(now.UtcDateTime));
        if (subscription.IsFailure)
        {
            return subscription.Error;
        }

        if (await companies.TaxNumberExistsAsync(company.TaxNumber, cancellationToken))
        {
            return CompanyErrors.TaxNumberTaken;
        }

        companies.Add(company);
        companies.AddLogo(logo.Value);
        billing.AddSubscription(subscription.Value);
        if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return CompanyErrors.TaxNumberTaken;
        }

        await audit.WriteAsync(
            new AuditEntry(CreateCompanyCommand.AuditAction, AuditOutcomes.Success, tenantId, context.UserId, "company", company.Id),
            cancellationToken);

        var s = subscription.Value;
        return UseCaseResult<CompanyDto>.Success(CompanyDto.From(company, s.EmployeeLimit));
    }
}
