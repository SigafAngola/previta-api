namespace Previta.Application.Clinical.Exams;

/// <summary>Dados do comprovativo do exame (o ficheiro descarrega-se à parte).</summary>
public sealed record ExamDocumentDto(string FileName, string ContentType, long SizeBytes, string? UploadedByName, DateTimeOffset UploadedAt, string DownloadUrl);

/// <summary>Ficheiro do comprovativo, para devolver tal como foi carregado.</summary>
public sealed record ExamDocumentFile(string FileName, string ContentType, byte[] Content);
