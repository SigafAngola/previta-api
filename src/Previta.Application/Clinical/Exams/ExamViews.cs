using Previta.Application.Clinical.Exams.Ports;
using Previta.Application.Identity.Ports;
using Previta.Application.Organization.Workers.Ports;
using Previta.Application.Security;
using Previta.Domain.Clinical.Exams;
using Previta.Domain.Identity;

namespace Previta.Application.Clinical.Exams;

/// <summary>
/// Monta o <see cref="ExamDto"/> e aplica a separação clínica: os dados de saúde só saem para quem tem
/// <see cref="Permissions.ClinicalRecordsRead"/> (ADR-025).
/// </summary>
internal sealed class ExamViews(AccessControl access, IWorkerRepository workers, IUserRepository users, IExamDocumentRepository documents, TimeProvider clock)
{
    public bool HasClinicalAccess => access.CanInTenant(Permissions.ClinicalRecordsRead).Allowed;

    public async Task<ExamDto> BuildAsync(OccupationalExam exam, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(exam);

        var worker = await workers.GetViewAsync(exam.WorkerId, cancellationToken)
            ?? throw new InvalidOperationException($"Exame {exam.Id} sem trabalhador.");
        var requestedBy = await NameOfAsync(exam.RequestedBy, cancellationToken);
        var examinedBy = exam.ExaminedBy is { } doctor ? await NameOfAsync(doctor, cancellationToken) : null;
        var clinical = HasClinicalAccess;

        var items = exam.Items
            .OrderBy(i => i.Name, StringComparer.CurrentCulture)
            .Select(i => clinical
                ? new ExamItemDto(i.Id, i.ExamTypeId, i.Name, i.HasResult, i.Outcome.ToString(), i.Result, i.PerformedAt)
                : new ExamItemDto(i.Id, i.ExamTypeId, i.Name, i.HasResult, null, null, null))
            .ToList();

        return new ExamDto(
            exam.Id,
            exam.WorkerId,
            worker.FullName,
            worker.DocumentNumber,
            worker.JobTitle,
            exam.CompanyId,
            worker.CompanyName,
            exam.Kind.ToString(),
            exam.Status.ToString(),
            exam.ScheduledFor,
            requestedBy,
            items,
            clinical,
            clinical ? exam.ClinicalNotes : null,
            exam.Aptitude?.ToString(),
            exam.Restrictions,
            exam.Recommendations,
            exam.ValidUntil,
            examinedBy,
            exam.CompletedAt,
            exam.CancellationReason,
            exam.CreatedAt,
            exam.Version,
            await DocumentAsync(exam.Id, cancellationToken),
            exam.IsExpired(DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime)));
    }

    /// <summary>Dados do comprovativo do exame (null se ainda não tiver).</summary>
    public async Task<ExamDocumentDto?> DocumentAsync(Guid examId, CancellationToken cancellationToken)
    {
        var info = await documents.GetInfoAsync(examId, cancellationToken);
        return info is null
            ? null
            : new ExamDocumentDto(info.FileName, info.ContentType, info.SizeBytes, await NameOfAsync(info.UploadedBy, cancellationToken), info.UploadedAt,
                $"/api/v1/clinical/exams/{examId}/document");
    }

    private async Task<string?> NameOfAsync(Guid userId, CancellationToken cancellationToken) =>
        (await users.GetByIdAsync(userId, cancellationToken))?.DisplayName;
}
