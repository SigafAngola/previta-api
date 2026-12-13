namespace Previta.Infrastructure.Email;

/// <summary>
/// Configuração do envio de email (secção <c>Email</c>). Credenciais SMTP vêm de variáveis de ambiente ou do cofre de
/// segredos (ex.: <c>Email__Smtp__Password</c>), nunca do repositório. Sem <c>Email:Smtp:Host</c>, os emails não são
/// enviados: ficam registados no log sem conteúdo (útil em testes).
/// </summary>
public sealed class EmailOptions
{
    public const string SectionName = "Email";

    /// <summary>Remetente (ex.: nao-responder@previta.ao). Obrigatório quando há SMTP.</summary>
    public string FromAddress { get; set; } = string.Empty;

    public string FromName { get; set; } = "PREVITA";

    /// <summary>Nome do produto mostrado no layout dos emails.</summary>
    public string ProductName { get; set; } = "PREVITA";

    /// <summary>Endereço do frontend, usado no rodapé dos emails. Opcional.</summary>
    public string? AppUrl { get; set; }

    /// <summary>Contacto de suporte mostrado no rodapé. Opcional.</summary>
    public string? SupportEmail { get; set; }

    public SmtpOptions Smtp { get; set; } = new();

    public bool IsSmtpConfigured => !string.IsNullOrWhiteSpace(Smtp.Host);
}

public sealed class SmtpOptions
{
    public string? Host { get; set; }

    public int Port { get; set; } = 587;

    /// <summary>Vazio = servidor sem autenticação (ex.: Mailpit em desenvolvimento).</summary>
    public string? Username { get; set; }

    public string? Password { get; set; }

    /// <summary>Auto, None, StartTls, StartTlsWhenAvailable ou SslOnConnect. Auto escolhe pelo porto (465 = SSL).</summary>
    public SmtpSecurity Security { get; set; } = SmtpSecurity.Auto;

    public int TimeoutSeconds { get; set; } = 30;
}

public enum SmtpSecurity
{
    Auto,
    None,
    StartTls,
    StartTlsWhenAvailable,
    SslOnConnect,
}
