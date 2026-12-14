using Previta.Domain.Clinical.Exams;

namespace Previta.Application.Reports;

/// <summary>Textos em português dos valores do domínio, como aparecem nos relatórios.</summary>
internal static class ReportLabels
{
    public static string Of(ExamKind? kind) => kind switch
    {
        ExamKind.Admission => "Admissão",
        ExamKind.Periodic => "Periódico",
        ExamKind.ReturnToWork => "Regresso ao trabalho",
        ExamKind.JobChange => "Mudança de função",
        ExamKind.Dismissal => "Saída",
        ExamKind.Occasional => "Ocasional",
        _ => string.Empty,
    };

    public static string Of(ExamStatus status) => status switch
    {
        ExamStatus.Requested => "Pedido (a aguardar marcação)",
        ExamStatus.Scheduled => "Marcado",
        ExamStatus.Completed => "Concluído",
        ExamStatus.Cancelled => "Cancelado",
        _ => status.ToString(),
    };

    public static string Of(Aptitude? aptitude) => aptitude switch
    {
        Aptitude.Fit => "Apto",
        Aptitude.FitWithRestrictions => "Apto com restrições",
        Aptitude.TemporarilyUnfit => "Inapto temporariamente",
        Aptitude.Unfit => "Inapto",
        _ => string.Empty,
    };

    public static string YesNo(bool value) => value ? "Sim" : "Não";
}

/// <summary>Textos da situação de vigilância e do resultado.</summary>
internal static class SurveillanceLabels
{
    public static string Of(SurveillanceStatus status) => status switch
    {
        SurveillanceStatus.Valid => "Válido",
        SurveillanceStatus.Expiring => "A vencer (30 dias)",
        SurveillanceStatus.Expired => "Vencido",
        SurveillanceStatus.NeverExamined => "Sem exame",
        _ => status.ToString(),
    };

    public static string Of(ExamOutcome? outcome) => outcome switch
    {
        ExamOutcome.Approved => "Aprovado",
        ExamOutcome.Failed => "Reprovado",
        _ => string.Empty,
    };
}
