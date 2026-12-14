using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Abstractions.Persistence;
using Previta.Application.Clinical.Exams.Ports;
using Previta.Application.Common;
using Previta.Application.Security;
using Previta.Domain.Clinical.Exams;
using Previta.Domain.Identity;

namespace Previta.Application.Clinical.Exams.UploadExamDocument;

/// <summary>
/// Carrega (ou substitui) o comprovativo do exame: PDF, PNG ou JPEG até 10 MB. Só o médico do trabalho
/// (<see cref="Permissions.ClinicalAptitudeIssue"/>); concluído o exame, só o médico que o concluiu.
/// </summary>
public sealed record UploadExamDocumentCommand(Guid ExamId, string? FileName, byte[]? Content) : ICommand<ExamDocumentDto>, IAuditedRequest
{
    public const string AuditAction = "clinical.exam_document_upload";

    /// <summary>Limite lido do pedido HTTP (a validação final é a do domínio).</summary>
    public const int MaxBytes = ExamDocument.MaxBytes;

    string IAuditedRequest.AuditAction => AuditAction;
}

internal sealed class UploadExamDocumentCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<UploadExamDocumentCommand>(access, Permissions.ClinicalAptitudeIssue);

internal sealed class UploadExamDocumentCommandHandler(
    AccessControl access,
    ITenantContext context,
    IOccupationalExamRepository exams,
    IExamDocumentRepository documents,
    ExamViews views,
    IAuditWriter audit,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<UploadExamDocumentCommand, ExamDocumentDto>
{
    public async Task<UseCaseResult<ExamDocumentDto>> HandleAsync(UploadExamDocumentCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (context.UserId is not { } userId)
        {
            return AccessErrors.Unauthenticated;
        }

        var exam = await exams.GetAsync(request.ExamId, cancellationToken);
        if (exam is null || !access.CanAccessCompany(Permissions.ClinicalAptitudeIssue, exam.TenantId, exam.CompanyId).Allowed)
        {
            return OccupationalExamErrors.NotFound;
        }

        var now = clock.GetUtcNow();
        var document = await documents.GetAsync(exam.Id, cancellationToken);
        if (document is null)
        {
            var created = ExamDocument.Create(exam, request.FileName, request.Content, userId, now);
            if (created.IsFailure)
            {
                return created.Error;
            }

            document = created.Value;
            documents.Add(document);
        }
        else
        {
            var replaced = document.Replace(exam, request.FileName, request.Content, userId, now);
            if (replaced.IsFailure)
            {
                return replaced.Error;
            }
        }

        if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return ConcurrencyErrors.Conflict;
        }

        await audit.WriteAsync(new AuditEntry(UploadExamDocumentCommand.AuditAction, AuditOutcomes.Success, exam.TenantId, userId, "exam", exam.Id, document.FileName), cancellationToken);
        return UseCaseResult<ExamDocumentDto>.Success(
            (await views.DocumentAsync(exam.Id, cancellationToken))!);
    }
}
