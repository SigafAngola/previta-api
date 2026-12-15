using Previta.Application.Abstractions.Persistence;
using Previta.Application.Clinical.Surveillance.Ports;
using Previta.Application.Security;
using Previta.Domain.Clinical.Exams;
using SurveillanceRule = Previta.Domain.Clinical.Exams.Surveillance;

namespace Previta.Application.Clinical.Surveillance.Digest;

/// <summary>
/// Resumo semanal para o RH e os administradores das empresas clientes: exames vencidos, a vencer nos próximos
/// 30 dias, sem exame e a conformidade de cada empresa do seu âmbito. Corre no tenant activo (o worker abre um
/// âmbito por tenant). Um envio por utilizador e por semana; sem nada a reportar, não envia.
/// </summary>
public sealed class SendSurveillanceDigests(
    ITenantContext context,
    ISurveillanceDigestStore store,
    ISurveillanceDigestEmails emails,
    IUnitOfWork unitOfWork)
{
    public const int MaxItems = 30;

    /// <summary>Angola está sempre em UTC+1.</summary>
    public static readonly TimeSpan LuandaOffset = TimeSpan.FromHours(1);

    /// <returns>Quantos emails foram enviados.</returns>
    public async Task<int> RunAsync(string organizationName, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (context.TenantId is not { } tenantId)
        {
            throw new InvalidOperationException("O resumo semanal corre dentro de um tenant.");
        }

        var today = DateOnly.FromDateTime(now.ToOffset(LuandaOffset).DateTime);
        var weekStart = SurveillanceDigest.WeekOf(today);
        var pending = new List<SurveillanceDigestEmail>();

        foreach (var recipient in await store.ListRecipientsAsync(cancellationToken))
        {
            if (await store.WasSentAsync(recipient.UserId, weekStart, cancellationToken))
            {
                continue;
            }

            var workers = await store.ReadWorkersAsync(recipient.CompanyScope, OccupationalExam.TodayOf(now), cancellationToken);
            if (Compose(recipient, organizationName, workers, today) is not { } email)
            {
                continue;
            }

            store.Add(SurveillanceDigest.Record(tenantId, recipient.UserId, weekStart, now.ToUniversalTime(), email.Totals.Expired, email.Totals.Expiring, email.Totals.NeverExamined));
            pending.Add(email);
        }

        // Regista primeiro e só depois envia: se outra instância já enviou esta semana (chave única), não repete.
        if (pending.Count == 0 || !await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return 0;
        }

        foreach (var email in pending)
        {
            await emails.SendAsync(email, cancellationToken);
        }

        return pending.Count;
    }

    /// <summary>Nulo quando não há vencidos, a vencer nem trabalhadores sem exame.</summary>
    public static SurveillanceDigestEmail? Compose(DigestRecipient recipient, string organizationName, IReadOnlyList<DigestWorker> workers, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(recipient);
        ArgumentNullException.ThrowIfNull(workers);

        var rows = workers
            .Select(w => (Worker: w, Status: SurveillanceRule.StatusOf(w.Examined, w.ValidUntil, today)))
            .ToList();
        var totals = Totals(rows.Select(r => r.Status).ToList());
        if (totals.Expired + totals.Expiring + totals.NeverExamined == 0)
        {
            return null;
        }

        var companies = rows
            .GroupBy(r => r.Worker.CompanyName, StringComparer.Ordinal)
            .Select(g => new DigestCompanyLine(g.Key, Totals(g.Select(r => r.Status).ToList())))
            .OrderBy(c => c.Totals.CompliancePercent)
            .ThenBy(c => c.Name, StringComparer.CurrentCulture)
            .ToList();

        var expired = Items(rows.Where(r => r.Status == SurveillanceStatus.Expired), today);
        var expiring = Items(rows.Where(r => r.Status == SurveillanceStatus.Expiring), today);
        return new SurveillanceDigestEmail(
            recipient.Email,
            recipient.DisplayName,
            organizationName,
            today,
            totals,
            companies,
            expired.Take(MaxItems).ToList(),
            Math.Max(0, expired.Count - MaxItems),
            expiring.Take(MaxItems).ToList(),
            Math.Max(0, expiring.Count - MaxItems));
    }

    private static DigestTotals Totals(List<SurveillanceStatus> statuses)
    {
        var expired = statuses.Count(s => s == SurveillanceStatus.Expired);
        var never = statuses.Count(s => s == SurveillanceStatus.NeverExamined);
        return new DigestTotals(
            statuses.Count,
            expired,
            statuses.Count(s => s == SurveillanceStatus.Expiring),
            never,
            SurveillanceRule.CompliancePercent(statuses.Count, expired, never));
    }

    private static List<DigestItem> Items(IEnumerable<(DigestWorker Worker, SurveillanceStatus Status)> rows, DateOnly today) =>
        rows
            .Select(r => r.Worker)
            .Where(w => w.ValidUntil is not null)
            .OrderBy(w => w.ValidUntil)
            .ThenBy(w => w.WorkerName, StringComparer.CurrentCulture)
            .Select(w => new DigestItem(
                w.WorkerName,
                w.DocumentNumber,
                w.CompanyName,
                w.ValidUntil!.Value,
                w.ValidUntil.Value.DayNumber - today.DayNumber,
                w.NextScheduledFor,
                w.HasPendingRequest))
            .ToList();
}
