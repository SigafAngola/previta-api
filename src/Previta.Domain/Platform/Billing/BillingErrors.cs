using Previta.Domain.Common;

namespace Previta.Domain.Platform.Billing;

public static class BillingErrors
{
    public static readonly Error AdhesionFeeInvalid =
        Error.Validation("PLATFORM.BILLING.ADHESION_FEE_INVALID", "O valor da adesão anual tem de ser maior que zero, com no máximo 2 casas decimais.");

    public static readonly Error PricePerEmployeeInvalid =
        Error.Validation("PLATFORM.BILLING.PRICE_PER_EMPLOYEE_INVALID", "O valor por colaborador não pode ser negativo e tem no máximo 2 casas decimais.");

    public static readonly Error NotesInvalid =
        Error.Validation("PLATFORM.BILLING.NOTES_INVALID", "As notas têm no máximo 500 caracteres.");

    public static readonly Error PricingNotConfigured =
        Error.Unprocessable("PLATFORM.BILLING.PRICING_NOT_CONFIGURED", "A tabela de preços ainda não foi definida. Defina a adesão anual e o valor por colaborador antes de registar empresas.");

    public static readonly Error SubscriptionNotFound =
        Error.NotFound("PLATFORM.BILLING.SUBSCRIPTION_NOT_FOUND", "A empresa não tem adesão activa.");

    public static readonly Error SubscriptionNotActive =
        Error.Unprocessable("PLATFORM.BILLING.SUBSCRIPTION_NOT_ACTIVE", "A adesão não está activa.");

    public static readonly Error EmployeeLimitInvalid =
        Error.Validation("PLATFORM.BILLING.EMPLOYEE_LIMIT_INVALID", "O limite de colaboradores deve estar entre 1 e 1 000 000.");

    public static readonly Error ExtensionPeriodsInvalid =
        Error.Validation("PLATFORM.BILLING.EXTENSION_PERIODS_INVALID", "Indique 1 a 12 meses (mensal) ou 1 a 52 semanas (semanal).");

    public static readonly Error ExtensionBeyondPeriod =
        Error.Unprocessable("PLATFORM.BILLING.EXTENSION_BEYOND_PERIOD", "O acréscimo passa do fim da adesão anual. Escolha menos tempo ou o pacote anual.");

    public static readonly Error EmployeeLimitReached =
        Error.Unprocessable("PLATFORM.BILLING.EMPLOYEE_LIMIT_REACHED", "A empresa atingiu o limite de colaboradores contratado. Peça ao administrador PREVITA para o aumentar.");
}
