using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Clinical.Exams.Ports;
using Previta.Application.Common;
using Previta.Application.Security;
using Previta.Domain.Clinical.Exams;
using Previta.Domain.Identity;

namespace Previta.Application.Clinical.Exams.GetExam;

internal sealed class GetExamQueryHandler(AccessControl access, ITenantContext context, IOccupationalExamRepository exams, ExamViews views, IAuditWriter audit)
    : IQueryHandler<GetExamQuery, ExamDto>
{
    public const string ClinicalReadAction = "clinical.record_read";

    public async Task<UseCaseResult<ExamDto>> HandleAsync(GetExamQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var exam = await exams.GetAsync(request.ExamId, cancellationToken);
        if (exam is null || !access.CanAccessCompany(Permissions.ClinicalExamsRead, exam.TenantId, exam.CompanyId).Allowed)
        {
            return OccupationalExamErrors.NotFound;
        }

        var view = await views.BuildAsync(exam, cancellationToken);

        // Acesso a dados de saúde fica registado: quem viu, que exame e quando.
        if (view.ClinicalAccess)
        {
            await audit.WriteAsync(new AuditEntry(ClinicalReadAction, AuditOutcomes.Success, exam.TenantId, context.UserId, "exam", exam.Id), cancellationToken);
        }

        return UseCaseResult<ExamDto>.Success(view);
    }
}
