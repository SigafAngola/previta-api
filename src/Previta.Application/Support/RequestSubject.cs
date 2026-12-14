namespace Previta.Application.Support;

/// <summary>
/// Utilizador a quem o pedido diz respeito mesmo sem sessão (ex.: login falhado) e a razão interna registada na
/// auditoria. Preenchido pelo escritor de auditoria; serve só para ligar um erro à organização certa no suporte.
/// </summary>
public sealed class RequestSubject
{
    public Guid? UserId { get; private set; }

    public string? Note { get; private set; }

    public void Record(Guid? userId, string? note)
    {
        if (userId is { } id)
        {
            UserId = id;
        }

        if (!string.IsNullOrWhiteSpace(note))
        {
            Note = note;
        }
    }
}
