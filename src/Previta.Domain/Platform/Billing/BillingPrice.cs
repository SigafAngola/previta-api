using Previta.Domain.Common;

namespace Previta.Domain.Platform.Billing;

/// <summary>
/// Tabela de preços da PREVITA, com versões (ADR-017, revisto em 13/12/2026). Regra de cobrança:
/// adesão anual (valor fixo por tenant) + valor por colaborador contratado. Os valores são definidos pela equipa
/// PREVITA na API, nunca no código; cada alteração cria uma nova versão e não mexe em subscrições já emitidas,
/// que guardam uma cópia dos valores.
/// </summary>
public sealed class BillingPrice : AggregateRoot
{
    public const string DefaultCurrency = "AOA";
    public const decimal MaxAmount = 1_000_000_000m;
    public const int NotesMaxLength = 500;

    private BillingPrice(Guid id, decimal annualAdhesionFee, decimal pricePerEmployee, string currency, DateTimeOffset effectiveFrom, string notes)
        : base(id)
    {
        AnnualAdhesionFee = annualAdhesionFee;
        PricePerEmployee = pricePerEmployee;
        Currency = currency;
        EffectiveFrom = effectiveFrom;
        Notes = notes;
    }

    private BillingPrice()
    {
        Currency = DefaultCurrency;
        Notes = string.Empty;
    }

    /// <summary>Valor da adesão por um ano (ex.: 200 000 Kz).</summary>
    public decimal AnnualAdhesionFee { get; private set; }

    /// <summary>Valor anual por colaborador contratado (variável, definido pela PREVITA).</summary>
    public decimal PricePerEmployee { get; private set; }

    /// <summary>Moeda ISO 4217. Só AOA (Kwanza) nesta fase.</summary>
    public string Currency { get; private set; }

    public DateTimeOffset EffectiveFrom { get; private set; }

    public string Notes { get; private set; }

    public static Result<BillingPrice> Create(Guid id, decimal annualAdhesionFee, decimal pricePerEmployee, DateTimeOffset effectiveFrom, string? notes)
    {
        if (!Money.IsValid(annualAdhesionFee) || annualAdhesionFee == 0)
        {
            return BillingErrors.AdhesionFeeInvalid;
        }

        if (!Money.IsValid(pricePerEmployee))
        {
            return BillingErrors.PricePerEmployeeInvalid;
        }

        var trimmed = notes?.Trim() ?? string.Empty;
        if (trimmed.Length > NotesMaxLength)
        {
            return BillingErrors.NotesInvalid;
        }

        return new BillingPrice(id, annualAdhesionFee, pricePerEmployee, DefaultCurrency, effectiveFrom, trimmed);
    }
}

/// <summary>Regras de valores monetários: não negativos, no máximo 2 casas decimais.</summary>
public static class Money
{
    public static bool IsValid(decimal amount) =>
        amount >= 0 && amount <= BillingPrice.MaxAmount && decimal.Round(amount, 2) == amount;
}
