using Microsoft.EntityFrameworkCore;
using Previta.Application.Clinical.Exams.Ports;
using Previta.Domain.Clinical.Exams;

namespace Previta.Infrastructure.Persistence.Repositories;

/// <summary>Comprovativos dos exames: filtro global de tenant e RLS em <c>clinical.exam_documents</c>.</summary>
internal sealed class ExamDocumentRepository(PrevitaDbContext db) : IExamDocumentRepository
{
    public Task<ExamDocument?> GetAsync(Guid examId, CancellationToken cancellationToken) =>
        db.ExamDocuments.FirstOrDefaultAsync(d => d.ExamId == examId, cancellationToken);

    public Task<ExamDocumentInfo?> GetInfoAsync(Guid examId, CancellationToken cancellationToken) =>
        db.ExamDocuments.AsNoTracking()
            .Where(d => d.ExamId == examId)
            .Select(d => new ExamDocumentInfo(d.FileName, d.ContentType, d.SizeBytes, d.UploadedBy, d.UploadedAt))
            .FirstOrDefaultAsync(cancellationToken);

    public void Add(ExamDocument document) => db.ExamDocuments.Add(document);
}
