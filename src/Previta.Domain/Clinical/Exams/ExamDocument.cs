using Previta.Domain.Common;

namespace Previta.Domain.Clinical.Exams;

/// <summary>
/// Comprovativo do exame (ex.: ficha de aptidão assinada e carimbada), em PDF ou imagem. Um por exame: carregar
/// outro substitui o anterior. Só o médico que faz o exame o carrega; a entidade empregadora (RH) consulta-o e
/// descarrega-o para apresentar à Inspecção Geral do Trabalho (IGT) e fica guardado no sistema.
/// </summary>
public sealed class ExamDocument : ITenantOwned
{
    public const int MaxBytes = 10 * 1024 * 1024;
    public const int FileNameMaxLength = 200;

    private ExamDocument(Guid examId, Guid tenantId)
    {
        ExamId = examId;
        TenantId = tenantId;
        FileName = string.Empty;
        ContentType = string.Empty;
        Content = [];
    }

    private ExamDocument()
    {
        FileName = string.Empty;
        ContentType = string.Empty;
        Content = [];
    }

    public Guid ExamId { get; private set; }

    public Guid TenantId { get; private set; }

    public string FileName { get; private set; }

    public string ContentType { get; private set; }

    public byte[] Content { get; private set; }

    public long SizeBytes { get; private set; }

    public Guid UploadedBy { get; private set; }

    public DateTimeOffset UploadedAt { get; private set; }

    /// <summary>
    /// Comprovativo de um exame que não foi cancelado. Concluído o exame, só o médico que o concluiu o carrega
    /// (é quem assina a ficha); antes disso, qualquer médico com acesso ao exame.
    /// </summary>
    public static Result<ExamDocument> Create(OccupationalExam exam, string? fileName, byte[]? content, Guid uploadedBy, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(exam);
        var document = new ExamDocument(exam.Id, exam.TenantId);
        var replaced = document.Replace(exam, fileName, content, uploadedBy, now);
        return replaced.IsSuccess ? document : replaced.Error;
    }

    public Result Replace(OccupationalExam exam, string? fileName, byte[]? content, Guid uploadedBy, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(exam);
        if (exam.Id != ExamId)
        {
            throw new ArgumentException("O comprovativo pertence a outro exame.", nameof(exam));
        }

        if (exam.Status == ExamStatus.Cancelled)
        {
            return Result.Failure(ExamDocumentErrors.ExamCancelled);
        }

        // Fora da data o exame é histórico: o comprovativo fica como estava.
        if (exam.IsExpired(OccupationalExam.TodayOf(now)))
        {
            return Result.Failure(ExamDocumentErrors.ExamExpired);
        }

        if (exam.Status == ExamStatus.Completed && exam.ExaminedBy != uploadedBy)
        {
            return Result.Failure(ExamDocumentErrors.NotExaminer);
        }

        if (content is null || content.Length == 0)
        {
            return Result.Failure(ExamDocumentErrors.Required);
        }

        var type = DetectType(content);
        if (content.Length > MaxBytes || type is null)
        {
            return Result.Failure(ExamDocumentErrors.Invalid);
        }

        FileName = CleanFileName(fileName, type);
        ContentType = type;
        Content = content;
        SizeBytes = content.Length;
        UploadedBy = uploadedBy;
        UploadedAt = now;
        return Result.Success();
    }

    /// <summary>Tipo pelo conteúdo (assinatura do ficheiro), nunca pelo nome ou pelo Content-Type enviado.</summary>
    public static string? DetectType(ReadOnlySpan<byte> data)
    {
        if (data.StartsWith("%PDF-"u8))
        {
            return "application/pdf";
        }

        if (data.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            return "image/png";
        }

        return data.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]) ? "image/jpeg" : null;
    }

    /// <summary>Só o nome (sem pastas), sem caracteres de controlo, com a extensão certa para o tipo detectado.</summary>
    private static string CleanFileName(string? fileName, string type)
    {
        var name = Path.GetFileNameWithoutExtension((fileName ?? string.Empty).Replace('\\', '/').Split('/')[^1]);
        name = new string(name.Where(c => !char.IsControl(c) && c is not '"' and not ';').ToArray()).Trim();
        if (name.Length == 0)
        {
            name = "comprovativo-exame";
        }

        var extension = type switch
        {
            "application/pdf" => ".pdf",
            "image/png" => ".png",
            _ => ".jpg",
        };
        var max = FileNameMaxLength - extension.Length;
        return (name.Length > max ? name[..max] : name) + extension;
    }
}

public static class ExamDocumentErrors
{
    public static readonly Error Required =
        Error.Validation("CLINICAL.EXAM.DOCUMENT_REQUIRED", "Escolha o ficheiro do comprovativo do exame.");

    public static readonly Error Invalid =
        Error.Validation("CLINICAL.EXAM.DOCUMENT_INVALID", $"O comprovativo tem de ser PDF, PNG ou JPEG, até {MaxMegabytes} MB.");

    public static readonly Error NotFound =
        Error.NotFound("CLINICAL.EXAM.DOCUMENT_NOT_FOUND", "Este exame ainda não tem comprovativo.");

    public static readonly Error ExamCancelled =
        Error.Conflict("CLINICAL.EXAM.DOCUMENT_EXAM_CANCELLED", "O exame foi cancelado: não leva comprovativo.");

    public static readonly Error ExamExpired =
        Error.Conflict("CLINICAL.EXAM.DOCUMENT_EXAM_EXPIRED", "O exame está fora da data: passou ao histórico e o comprovativo já não pode ser alterado.");

    public static readonly Error NotExaminer =
        Error.Forbidden("CLINICAL.EXAM.DOCUMENT_NOT_EXAMINER", "Só o médico que concluiu o exame pode carregar o comprovativo.");

    private const int MaxMegabytes = ExamDocument.MaxBytes / (1024 * 1024);
}
