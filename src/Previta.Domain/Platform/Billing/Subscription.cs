using Previta.Domain.Common;

namespace Previta.Domain.Platform.Billing;

/// <summary>Estados de cobrança (ADR-017). Mudam por acção registada ou por data, sempre auditados.</summary>
public enum ChargeStatus
{
    Unpaid,
    Paid,
    Expired,
    Cancelled,
}

public enum ChargeKind
{
    /// <summary>Adesão anual ao sistema.</summary>
    Adhesion,

    /// <summary>Colaboradores contratados no registo.</summary>
    Employees,

    /// <summary>Colaboradores acrescentados quando o administrador aumenta o limite.</summary>
    AdditionalEmployees,
}

public enum SubscriptionStatus
{
    Active,
    Expired,
    Cancelled,
}

/// <summary>
/// Adesão anual de uma empresa cliente (Company) ao sistema, decidida pelo dono do produto em 13/12/2026.
/// Fica no schema platform (sem RLS) porque é a relação comercial PREVITA ↔ empresa, gerida pela equipa PREVITA.
/// Também guarda o limite de colaboradores contratado: só a equipa PREVITA o aumenta. Guarda uma cópia dos preços em vigor na data de emissão, por isso alterar a tabela
/// de preços não muda o que já foi cobrado. Total = adesão + colaboradores contratados × valor por colaborador
/// (+ acréscimos de limite). A factura fiscal continua a ser emitida fora da plataforma e anexada ao pagamento.
/// </summary>
public sealed class Subscription : AggregateRoot
{
    public const int PeriodMonths = 12;

    private readonly List<SubscriptionCharge> _charges = [];

    public const int MaxEmployeeLimit = 1_000_000;

    private Subscription(Guid id, Guid tenantId, Guid companyId, Guid priceId, decimal annualAdhesionFee, decimal pricePerEmployee, string currency, DateOnly periodStart, int employeeLimit)
        : base(id)
    {
        TenantId = tenantId;
        CompanyId = companyId;
        EmployeeLimit = employeeLimit;
        BillingPriceId = priceId;
        AnnualAdhesionFee = annualAdhesionFee;
        PricePerEmployee = pricePerEmployee;
        Currency = currency;
        PeriodStart = periodStart;
        PeriodEnd = periodStart.AddMonths(PeriodMonths).AddDays(-1);
        Status = SubscriptionStatus.Active;
    }

    private Subscription()
    {
        Currency = BillingPrice.DefaultCurrency;
    }

    public Guid TenantId { get; private set; }

    /// <summary>Empresa cliente que paga a adesão.</summary>
    public Guid CompanyId { get; private set; }

    /// <summary>Número máximo de colaboradores que a empresa pode registar (contratado no registo).</summary>
    public int EmployeeLimit { get; private set; }

    /// <summary>Versão da tabela de preços usada na emissão.</summary>
    public Guid BillingPriceId { get; private set; }

    public decimal AnnualAdhesionFee { get; private set; }

    /// <summary>Valor por colaborador desta subscrição (cópia da tabela em vigor na emissão).</summary>
    public decimal PricePerEmployee { get; private set; }

    public string Currency { get; private set; }

    public DateOnly PeriodStart { get; private set; }

    /// <summary>Último dia coberto (um ano menos um dia).</summary>
    public DateOnly PeriodEnd { get; private set; }

    public SubscriptionStatus Status { get; private set; }

    public IReadOnlyList<SubscriptionCharge> Charges => _charges.AsReadOnly();

    public decimal TotalAmount => _charges.Where(c => c.Status != ChargeStatus.Cancelled).Sum(c => c.Amount);

    public decimal OutstandingAmount => _charges.Where(c => c.Status == ChargeStatus.Unpaid).Sum(c => c.Amount);

    /// <summary>
    /// Emite a adesão anual com as duas cobranças iniciais: adesão e colaboradores contratados.
    /// </summary>
    public static Result<Subscription> Start(Guid id, Guid tenantId, Guid companyId, BillingPrice price, int employeeLimit, DateOnly periodStart)
    {
        ArgumentNullException.ThrowIfNull(price);
        if (employeeLimit is < 1 or > MaxEmployeeLimit)
        {
            return BillingErrors.EmployeeLimitInvalid;
        }

        var perEmployee = price.PricePerEmployee;
        var subscription = new Subscription(id, tenantId, companyId, price.Id, price.AnnualAdhesionFee, perEmployee, price.Currency, periodStart, employeeLimit);
        subscription._charges.Add(SubscriptionCharge.Create(ChargeKind.Adhesion, 1, price.AnnualAdhesionFee, periodStart));
        subscription._charges.Add(SubscriptionCharge.Create(ChargeKind.Employees, employeeLimit, perEmployee, periodStart));
        return subscription;
    }

    /// <summary>
    /// Aumenta o limite de colaboradores (só aumenta) e emite a cobrança dos colaboradores acrescentados, ao valor
    /// por colaborador desta subscrição. Sem pro-rata nesta versão (decisão pendente do dono do produto).
    /// </summary>
    public Result<SubscriptionCharge> IncreaseEmployeeLimit(int newLimit, DateOnly on)
    {
        if (Status != SubscriptionStatus.Active)
        {
            return BillingErrors.SubscriptionNotActive;
        }

        if (newLimit > MaxEmployeeLimit)
        {
            return BillingErrors.EmployeeLimitInvalid;
        }

        if (newLimit <= EmployeeLimit)
        {
            return BillingErrors.EmployeeLimitNotIncreased;
        }

        var charge = SubscriptionCharge.Create(ChargeKind.AdditionalEmployees, newLimit - EmployeeLimit, PricePerEmployee, on);
        _charges.Add(charge);
        EmployeeLimit = newLimit;
        return charge;
    }

    /// <summary>
    /// Verifica se ainda cabem <paramref name="adding"/> colaboradores, dado o número já registado.
    /// O módulo de colaboradores (Fase 4) chama esta regra antes de cada registo ou importação.
    /// </summary>
    public Result EnsureEmployeeCapacity(int currentlyRegistered, int adding = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(currentlyRegistered);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(adding);

        return (long)currentlyRegistered + adding > EmployeeLimit
            ? Result.Failure(BillingErrors.EmployeeLimitReached)
            : Result.Success();
    }
}

/// <summary>Linha de cobrança (boletim). Quantidade × preço unitário = valor.</summary>
public sealed class SubscriptionCharge : Entity
{
    private SubscriptionCharge(Guid id, ChargeKind kind, int quantity, decimal unitPrice, DateOnly issuedOn)
        : base(id)
    {
        Kind = kind;
        Quantity = quantity;
        UnitPrice = unitPrice;
        Amount = quantity * unitPrice;
        IssuedOn = issuedOn;
        Status = ChargeStatus.Unpaid;
    }

    private SubscriptionCharge()
    {
    }

    public ChargeKind Kind { get; private set; }

    public int Quantity { get; private set; }

    public decimal UnitPrice { get; private set; }

    public decimal Amount { get; private set; }

    public DateOnly IssuedOn { get; private set; }

    public ChargeStatus Status { get; private set; }

    internal static SubscriptionCharge Create(ChargeKind kind, int quantity, decimal unitPrice, DateOnly issuedOn) =>
        new(Guid.CreateVersion7(), kind, quantity, unitPrice, issuedOn);
}
