using Previta.Domain.Common;

namespace Previta.Application.Reports;

public static class ReportErrors
{
    public const int MaxRows = 50_000;

    public static readonly Error PeriodInvalid =
        Error.Validation("REPORTS.PERIOD_INVALID", "A data inicial tem de ser anterior ou igual à final.");

    public static readonly Error CompanyEmailMissing =
        Error.Unprocessable("REPORTS.COMPANY_EMAIL_MISSING", "A empresa não tem email de contacto. Escolha outro destinatário ou indique o email.");

    public static readonly Error EmailInvalid =
        Error.Validation("REPORTS.EMAIL_INVALID", "Há um email inválido nos destinatários.");

    public static readonly Error TooLarge =
        Error.Validation("REPORTS.TOO_LARGE", $"O relatório passa de {MaxRows:N0} linhas. Escolha uma empresa ou um período mais curto.");
}
