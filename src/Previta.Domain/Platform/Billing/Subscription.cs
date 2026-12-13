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

    /// <summary>Colaboradores acrescentados pela equipa PREVITA, por um período.</summary>
    AdditionalEmployees,
}

/// <summary>Período escolhido para colaboradores acrescentados (decisão do dono do produto, 13/12/2026).</summary>
public enum ExtensionPeriod
{
    /// <summary>Entram no pacote anual da empresa até ao fim do período; pagam os meses que faltam (mês começado conta inteiro).</summary>
    Annual,

    /// <summary>N meses a contar de hoje; cada mês custa 1/12 do valor anual por colaborador.</summary>
    Monthly,

    /// <summary>N semanas a contar de hoje; cada semana custa 1/52 do valor anual por colaborador.</summary>
    Weekly,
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
/// Guarda o limite de colaboradores contratado e os acréscimos temporários; só a equipa PREVITA os altera.
/// Guarda uma cópia dos preços em vigor na data de emissão, por isso alterar a tabela de preços não muda o que já foi
/// cobrado. O valor por colaborador pode ser diferente em cada empresa (negociado pela PREVITA).
/// A factura fiscal continua a ser emitida fora da plataforma e anexada ao pagamento.
/// </summary>
public sealed class Subscription : AggregateRoot
{
    public const int PeriodMonths = 12;
    public const int MaxEmployeeLimit = 1_000_000;
    public const int MaxMonths = 12;
    public const int MaxWeeks = 52;

    private readonly List<SubscriptionCharge> _charges = [];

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

    /// <summary>Colaboradores contratados no registo (limite base, válido todo o período).</summary>
    public int EmployeeLimit { get; private set; }

    /// <summary>Versão da tabela de preços usada na emissão.</summary>
    public Guid BillingPriceId { get; private set; }

    public decimal AnnualAdhesionFee { get; private set; }

    /// <summary>Valor anual por colaborador desta empresa: o da tabela na emissão ou o negociado pela PREVITA.</summary>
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

        var subscription = new Subscription(id, tenantId, companyId, price.Id, price.AnnualAdhesionFee, price.PricePerEmployee, price.Currency, periodStart, employeeLimit);
        subscription._charges.Add(SubscriptionCharge.Create(ChargeKind.Adhesion, 1, price.AnnualAdhesionFee, price.AnnualAdhesionFee, periodStart, null, null, null));
        subscription._charges.Add(SubscriptionCharge.Create(ChargeKind.Employees, employeeLimit, price.PricePerEmployee, employeeLimit * price.PricePerEmployee, periodStart, null, null, null));
        return subscription;
    }

    /// <summary>Limite em vigor no dia: contratados + acréscimos válidos nesse dia.</summary>
    public int EffectiveEmployeeLimit(DateOnly on) =>
        EmployeeLimit + _charges.Where(c => c.IsActiveExtensionOn(on)).Sum(c => c.Quantity);

    /// <summary>
    /// Define o valor por colaborador negociado para esta empresa. Recalcula a cobrança dos colaboradores contratados
    /// se ainda não estiver paga; cobranças pagas ou de acréscimos já emitidos não mudam.
    /// </summary>
    public Result SetPricePerEmployee(decimal price)
    {
        if (Status != SubscriptionStatus.Active)
        {
            return Result.Failure(BillingErrors.SubscriptionNotActive);
        }

        if (!Money.IsValid(price))
        {
            return Result.Failure(BillingErrors.PricePerEmployeeInvalid);
        }

        PricePerEmployee = price;
        foreach (var charge in _charges.Where(c => c.Kind == ChargeKind.Employees && c.Status == ChargeStatus.Unpaid))
        {
            charge.Reprice(price, charge.Quantity * price);
        }

        return Result.Success();
    }

    /// <summary>
    /// Acrescenta colaboradores por um período e emite a cobrança desse tempo, ao valor por colaborador desta empresa:
    /// anual (até ao fim do período, meses que faltam), mensal (N × 1/12) ou semanal (N × 1/52).
    /// O acréscimo nunca passa do fim do período da adesão.
    /// </summary>
    public Result<SubscriptionCharge> AddEmployees(int quantity, ExtensionPeriod period, int periods, DateOnly on)
    {
        if (Status != SubscriptionStatus.Active)
        {
            return BillingErrors.SubscriptionNotActive;
        }

        if (quantity < 1 || EmployeeLimit + (long)quantity > MaxEmployeeLimit)
        {
            return BillingErrors.EmployeeLimitInvalid;
        }

        if (on < PeriodStart || on > PeriodEnd)
        {
            return BillingErrors.SubscriptionNotActive;
        }

        int count;
        DateOnly validUntil;
        decimal unitPrice;
        switch (period)
        {
            case ExtensionPeriod.Annual:
                count = MonthsUntilPeriodEnd(on);
                validUntil = PeriodEnd;
                unitPrice = PricePerEmployee * count / 12m;
                break;
            case ExtensionPeriod.Monthly when periods is >= 1 and <= MaxMonths:
                count = periods;
                validUntil = on.AddMonths(periods).AddDays(-1);
                unitPrice = PricePerEmployee * periods / 12m;
                break;
            case ExtensionPeriod.Weekly when periods is >= 1 and <= MaxWeeks:
                count = periods;
                validUntil = on.AddDays((7 * periods) - 1);
                unitPrice = PricePerEmployee * periods / 52m;
                break;
            default:
                return BillingErrors.ExtensionPeriodsInvalid;
        }

        if (validUntil > PeriodEnd)
        {
            return BillingErrors.ExtensionBeyondPeriod;
        }

        unitPrice = decimal.Round(unitPrice, 2, MidpointRounding.AwayFromZero);
        var charge = SubscriptionCharge.Create(ChargeKind.AdditionalEmployees, quantity, unitPrice, quantity * unitPrice, on, validUntil, period, count);
        _charges.Add(charge);
        return charge;
    }

    /// <summary>
    /// Verifica se ainda cabem <paramref name="adding"/> colaboradores no dia <paramref name="on"/>, dado o número já
    /// registado. O módulo de colaboradores (Fase 4) chama esta regra antes de cada registo ou importação.
    /// </summary>
    public Result EnsureEmployeeCapacity(int currentlyRegistered, DateOnly on, int adding = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(currentlyRegistered);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(adding);

        return (long)currentlyRegistered + adding > EffectiveEmployeeLimit(on)
            ? Result.Failure(BillingErrors.EmployeeLimitReached)
            : Result.Success();
    }

    /// <summary>Meses (o mês começado conta inteiro) de <paramref name="on"/> até ao fim do período.</summary>
    private int MonthsUntilPeriodEnd(DateOnly on)
    {
        var months = 1;
        while (months < PeriodMonths && on.AddMonths(months).AddDays(-1) < PeriodEnd)
        {
            months++;
        }

        return months;
    }
}

/// <summary>Linha de cobrança (boletim). Quantidade × preço unitário = valor.</summary>
public sealed class SubscriptionCharge : Entity
{
    private SubscriptionCharge(Guid id, ChargeKind kind, int quantity, decimal unitPrice, decimal amount, DateOnly issuedOn, DateOnly? validUntil, ExtensionPeriod? period, int? periods)
        : base(id)
    {
        Kind = kind;
        Quantity = quantity;
        UnitPrice = unitPrice;
        Amount = amount;
        IssuedOn = issuedOn;
        ValidUntil = validUntil;
        Period = period;
        Periods = periods;
        Status = ChargeStatus.Unpaid;
    }

    private SubscriptionCharge()
    {
    }

    public ChargeKind Kind { get; private set; }

    public int Quantity { get; private set; }

    /// <summary>Preço por unidade no tempo cobrado (para acréscimos: por colaborador, pelo período escolhido).</summary>
    public decimal UnitPrice { get; private set; }

    public decimal Amount { get; private set; }

    public DateOnly IssuedOn { get; private set; }

    /// <summary>Só acréscimos: último dia em que os colaboradores acrescentados contam para o limite.</summary>
    public DateOnly? ValidUntil { get; private set; }

    public ExtensionPeriod? Period { get; private set; }

    /// <summary>Só acréscimos: meses ou semanas cobrados.</summary>
    public int? Periods { get; private set; }

    public ChargeStatus Status { get; private set; }

    internal bool IsActiveExtensionOn(DateOnly on) =>
        Kind == ChargeKind.AdditionalEmployees && Status != ChargeStatus.Cancelled && IssuedOn <= on && ValidUntil >= on;

    internal void Reprice(decimal unitPrice, decimal amount)
    {
        UnitPrice = unitPrice;
        Amount = amount;
    }

    internal static SubscriptionCharge Create(ChargeKind kind, int quantity, decimal unitPrice, decimal amount, DateOnly issuedOn, DateOnly? validUntil, ExtensionPeriod? period, int? periods) =>
        new(Guid.CreateVersion7(), kind, quantity, unitPrice, amount, issuedOn, validUntil, period, periods);
}
