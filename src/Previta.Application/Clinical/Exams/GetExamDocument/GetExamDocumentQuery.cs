using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Clinical.Exams.Ports;
using Previta.Application.Common;
using Previta.Application.Security;
using Previta.Domain.Clinical.Exams;
using Previta.Domain.Identity;

namespace Previta.Application.Clinical.Exams.GetExamDocument;

/// <summary>
/// Descarrega o comprovativo do exame. Quem vê o exame vê o comprovativo, incluindo o RH da empresa cliente,
/// que o apresenta à Inspecção Geral do Trabalho (IGT). Cada descarga fica auditada.
/// </summary>
public sealed record GetExamDocumentQuery(Guid ExamId) : IQuery<ExamDocumentFile>;

internal sealed class GetExamDocumentQueryAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<GetExamDocumentQuery>(access, Permissions.ClinicalExamsRead);

internal sealed class GetExamDocumentQueryHandler(
    AccessControl access,
    ITenantContext context,
    IOccupationalExamRepository exams,
    IExamDocumentRepository documents,
    IAuditWriter audit) : IQueryHandler<GetExamDocumentQuery, ExamDocumentFile>
{
    public const string AuditAction = "clinical.exam_document_read";

    public async Task<UseCaseResult<ExamDocumentFile>> HandleAsync(GetExamDocumentQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var exam = await exams.GetAsync(request.ExamId, cancellationToken);
        if (exam is null || !access.CanAccessCompany(Permissions.ClinicalExamsRead, exam.TenantId, exam.CompanyId).Allowed)
        {
            return OccupationalExamErrors.NotFound;
        }

        var document = await documents.GetAsync(exam.Id, cancellationToken);
        if (document is null)
        {
            return ExamDocumentErrors.NotFound;
        }

        await audit.WriteAsync(new AuditEntry(AuditAction, AuditOutcomes.Success, exam.TenantId, context.UserId, "exam", exam.Id), cancellationToken);
        return UseCaseResult<ExamDocumentFile>.Success(new ExamDocumentFile(document.FileName, document.ContentType, document.Content));
    }
}
