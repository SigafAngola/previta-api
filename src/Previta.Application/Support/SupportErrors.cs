using Previta.Domain.Common;

namespace Previta.Application.Support;

public static class SupportErrors
{
    public static readonly Error ReportNotFound =
        Error.NotFound("SUPPORT.ERROR_REPORT.NOT_FOUND", "Não há nenhum erro com esta referência na sua organização.");
}
