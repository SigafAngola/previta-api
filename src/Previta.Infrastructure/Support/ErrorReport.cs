namespace Previta.Infrastructure.Support;

/// <summary>
/// Resposta de erro registada para suporte (schema <c>ops</c>). Só metadados: nunca o corpo do pedido, a query string,
/// passwords ou tokens. O papel da aplicação tem SELECT e INSERT, sob RLS.
/// </summary>
internal sealed class ErrorReport
{
    public const int ReferenceMaxLength = 64;
    public const int CodeMaxLength = 100;
    public const int MessageMaxLength = 500;
    public const int NoteMaxLength = 300;
    public const int MethodMaxLength = 10;
    public const int PathMaxLength = 300;

    public Guid Id { get; set; }

    public string Reference { get; set; } = string.Empty;

    public DateTimeOffset OccurredAt { get; set; }

    public Guid? TenantId { get; set; }

    public Guid? UserId { get; set; }

    public int Status { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    public string? Note { get; set; }

    public string Method { get; set; } = string.Empty;

    public string Path { get; set; } = string.Empty;
}
