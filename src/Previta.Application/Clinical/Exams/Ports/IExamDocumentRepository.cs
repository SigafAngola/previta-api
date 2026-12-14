using Previta.Domain.Clinical.Exams;

namespace Previta.Application.Clinical.Exams.Ports;

/// <summary>Comprovativos dos exames do tenant activo (filtro global e RLS em <c>clinical.exam_documents</c>).</summary>
public interface IExamDocumentRepository
{
    /// <summary>Comprovativo com o conteúdo, para descarregar ou substituir.</summary>
    Task<ExamDocument?> GetAsync(Guid examId, CancellationToken cancellationToken);

    /// <summary>Só os dados do ficheiro (sem o conteúdo), para mostrar no exame.</summary>
    Task<ExamDocumentInfo?> GetInfoAsync(Guid examId, CancellationToken cancellationToken);

    void Add(ExamDocument document);
}

public sealed record ExamDocumentInfo(string FileName, string ContentType, long SizeBytes, Guid UploadedBy, DateTimeOffset UploadedAt);
