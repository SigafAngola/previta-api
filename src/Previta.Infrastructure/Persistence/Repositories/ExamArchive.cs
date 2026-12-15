using System.Linq.Expressions;
using Previta.Domain.Clinical.Exams;

namespace Previta.Infrastructure.Persistence.Repositories;

/// <summary>
/// A regra de <see cref="OccupationalExam.IsExpired"/> em forma de consulta: exames fora da data (concluídos com a
/// aptidão vencida e marcados cuja data já passou) estão no histórico e não contam como actuais.
/// </summary>
internal static class ExamArchive
{
    /// <summary>Início do dia (UTC): marcado antes disto = data passada.</summary>
    public static DateTimeOffset StartOf(DateOnly today) => new(today.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

    public static Expression<Func<OccupationalExam, bool>> Expired(DateOnly today)
    {
        var start = StartOf(today);
        return e => (e.Status == ExamStatus.Completed && e.ValidUntil != null && e.ValidUntil < today)
            || (e.Status == ExamStatus.Scheduled && e.ScheduledFor != null && e.ScheduledFor < start);
    }

    public static Expression<Func<OccupationalExam, bool>> Current(DateOnly today)
    {
        var start = StartOf(today);
        return e => !((e.Status == ExamStatus.Completed && e.ValidUntil != null && e.ValidUntil < today)
            || (e.Status == ExamStatus.Scheduled && e.ScheduledFor != null && e.ScheduledFor < start));
    }
}
