using System.Globalization;
using Previta.Application.Identity.Ports;

namespace Previta.Infrastructure.Email;

/// <summary>Monta os emails de identidade a partir dos templates e põe-nos na fila de envio.</summary>
internal sealed class IdentityEmails(EmailQueue queue, EmailTemplateRenderer renderer, EmailOptions options, TimeProvider clock) : IIdentityEmails
{
    private static readonly TimeZoneInfo Luanda = FindLuanda();

    public Task SendPasswordResetCodeAsync(PasswordResetCodeEmail email, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(email);

        var minutes = ((int)Math.Ceiling(email.ValidFor.TotalMinutes)).ToString(CultureInfo.InvariantCulture);
        var subject = $"Código para recuperar a sua password {options.ProductName}";
        var (html, text) = renderer.Render(
            "password-reset-code",
            subject,
            $"Use este código nos próximos {minutes} minutos. Não o partilhe com ninguém.",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["displayName"] = email.DisplayName,
                ["code"] = email.Code,
                ["minutes"] = minutes,
                ["productName"] = options.ProductName,
            },
            Layout());

        queue.Enqueue(new EmailMessage(email.To, email.DisplayName, subject, html, text, "password_reset_code"));
        return Task.CompletedTask;
    }

    public Task SendPasswordChangedAsync(PasswordChangedEmail email, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(email);

        var when = TimeZoneInfo.ConvertTime(email.ChangedAt, Luanda).ToString("dd/MM/yyyy 'às' HH:mm", CultureInfo.InvariantCulture);
        var subject = $"A sua password {options.ProductName} foi alterada";
        var (html, text) = renderer.Render(
            "password-changed",
            subject,
            "Se não foi você, contacte o suporte imediatamente.",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["displayName"] = email.DisplayName,
                ["changedAt"] = when,
                ["productName"] = options.ProductName,
            },
            Layout());

        queue.Enqueue(new EmailMessage(email.To, email.DisplayName, subject, html, text, "password_changed"));
        return Task.CompletedTask;
    }

    private EmailLayoutValues Layout() =>
        new(options.ProductName, options.AppUrl, options.SupportEmail, clock.GetUtcNow().Year);

    private static TimeZoneInfo FindLuanda()
    {
        // Angola não tem hora de Verão (UTC+1). Sem base de dados de fusos (imagens mínimas), usa o desvio fixo.
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Africa/Luanda");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.CreateCustomTimeZone("WAT", TimeSpan.FromHours(1), "Hora de Angola", "WAT");
        }
    }
}
