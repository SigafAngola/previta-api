using System.Globalization;
using System.Net;
using System.Text;
using Previta.Application.Clinical.Surveillance.Ports;

namespace Previta.Infrastructure.Email;

/// <summary>Resumo semanal de exames vencidos e a vencer para o RH (layout e fila comuns).</summary>
internal sealed class SurveillanceDigestEmails(EmailQueue queue, EmailTemplateRenderer renderer, EmailOptions options, TimeProvider clock) : ISurveillanceDigestEmails
{
    private const string Cell = "padding:6px 8px;border-bottom:1px solid #eef2f1;font-size:13px;line-height:18px;";
    private const string Head = "padding:6px 8px;border-bottom:1px solid #d7e2df;font-size:12px;font-weight:700;color:#6b7280;text-align:left;";

    public Task SendAsync(SurveillanceDigestEmail email, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(email);

        var t = email.Totals;
        var subject = Subject(t);
        var (html, text) = renderer.Render(
            "surveillance-digest",
            subject,
            $"Conformidade {t.CompliancePercent}%: {t.Expired} vencidos, {t.Expiring} a vencer, {t.NeverExamined} sem exame.",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["productName"] = options.ProductName,
                ["displayName"] = email.DisplayName,
                ["organizationName"] = email.OrganizationName,
                ["today"] = Date(email.Today),
                ["summaryHtml"] = SummaryHtml(t),
                ["summaryText"] = $"CONFORMIDADE: {t.CompliancePercent}% ({t.ActiveWorkers - t.Expired - t.NeverExamined} de {t.ActiveWorkers} colaboradores com o exame em dia)\n- Vencidos: {t.Expired}\n- A vencer (30 dias): {t.Expiring}\n- Sem exame: {t.NeverExamined}\n",
                ["companiesHtml"] = email.Companies.Count > 1 ? CompaniesHtml(email.Companies) : string.Empty,
                ["companiesText"] = email.Companies.Count > 1 ? CompaniesText(email.Companies) : string.Empty,
                ["expiredHtml"] = ItemsHtml("Vencidos", "#b42318", email.Expired, email.MoreExpired, expired: true),
                ["expiredText"] = ItemsText("VENCIDOS", email.Expired, email.MoreExpired, expired: true),
                ["expiringHtml"] = ItemsHtml("A vencer nos próximos 30 dias", "#c2570c", email.Expiring, email.MoreExpiring, expired: false),
                ["expiringText"] = ItemsText("A VENCER NOS PRÓXIMOS 30 DIAS", email.Expiring, email.MoreExpiring, expired: false),
                ["buttonHtml"] = ButtonHtml("Ver vencidos e a vencer"),
                ["appLinkText"] = AppUri() is { } app ? $"\nVer no sistema: {new Uri(app, "vigilancia")}\n" : string.Empty,
            },
            new EmailLayoutValues(options.ProductName, options.AppUrl, options.SupportEmail, clock.GetUtcNow().Year));

        queue.Enqueue(new EmailMessage(email.To, email.DisplayName, subject, html, text, "surveillance_digest"));
        return Task.CompletedTask;
    }

    public static string Subject(DigestTotals t)
    {
        var parts = new List<string>();
        if (t.Expired > 0)
        {
            parts.Add(t.Expired == 1 ? "1 exame vencido" : $"{t.Expired} exames vencidos");
        }

        if (t.Expiring > 0)
        {
            parts.Add(t.Expiring == 1 ? "1 a vencer" : $"{t.Expiring} a vencer");
        }

        if (t.NeverExamined > 0)
        {
            parts.Add(t.NeverExamined == 1 ? "1 sem exame" : $"{t.NeverExamined} sem exame");
        }

        return $"Resumo semanal: {string.Join(", ", parts)} (conformidade {t.CompliancePercent}%)";
    }

    private static string SummaryHtml(DigestTotals t)
    {
        var colour = t.CompliancePercent >= 90 ? "#1d7a45" : t.CompliancePercent >= 70 ? "#c2570c" : "#b42318";
        var level = t.CompliancePercent >= 90 ? "boa" : t.CompliancePercent >= 70 ? "a melhorar" : "crítica";
        return $"""
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="border:1px solid #e2e8e6;border-radius:10px;margin-bottom:24px;">
              <tr>
                <td style="padding:18px 24px 4px 24px;font-size:13px;font-weight:700;letter-spacing:1px;text-transform:uppercase;color:#0f766e;">Conformidade</td>
              </tr>
              <tr>
                <td style="padding:0 24px 6px 24px;font-size:30px;line-height:38px;font-weight:700;color:{colour};">{t.CompliancePercent}% <span style="font-size:14px;font-weight:600;">({level})</span></td>
              </tr>
              <tr>
                <td style="padding:0 24px 16px 24px;font-size:13px;color:#6b7280;">{t.ActiveWorkers - t.Expired - t.NeverExamined} de {t.ActiveWorkers} colaboradores activos com o exame em dia.</td>
              </tr>
              <tr>
                <td style="padding:0 24px 18px 24px;">
                  <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="font-size:14px;line-height:22px;">
                    <tr><td style="padding:4px 0;color:#b42318;font-weight:600;">Vencidos</td><td align="right" style="padding:4px 0;font-weight:700;">{t.Expired}</td></tr>
                    <tr><td style="padding:4px 0;color:#c2570c;font-weight:600;">A vencer (30 dias)</td><td align="right" style="padding:4px 0;font-weight:700;">{t.Expiring}</td></tr>
                    <tr><td style="padding:4px 0;color:#6b7280;font-weight:600;">Sem exame</td><td align="right" style="padding:4px 0;font-weight:700;">{t.NeverExamined}</td></tr>
                  </table>
                </td>
              </tr>
            </table>
            """;
    }

    private static string CompaniesHtml(IReadOnlyList<DigestCompanyLine> companies)
    {
        var rows = new StringBuilder();
        foreach (var c in companies)
        {
            rows.Append(CultureInfo.InvariantCulture, $"""<tr><td style="{Cell}">{E(c.Name)}</td><td align="right" style="{Cell}font-weight:700;">{c.Totals.CompliancePercent}%</td><td align="right" style="{Cell}">{c.Totals.Expired}</td><td align="right" style="{Cell}">{c.Totals.Expiring}</td><td align="right" style="{Cell}">{c.Totals.NeverExamined}</td></tr>""");
        }

        return $"""
            <p style="margin:0 0 8px 0;font-size:15px;font-weight:700;color:#0b4f4a;">Por empresa</p>
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin-bottom:24px;">
              <tr><th style="{Head}">Empresa</th><th style="{Head}text-align:right;">Conformidade</th><th style="{Head}text-align:right;">Vencidos</th><th style="{Head}text-align:right;">A vencer</th><th style="{Head}text-align:right;">Sem exame</th></tr>
              {rows}
            </table>
            """;
    }

    private static string CompaniesText(IReadOnlyList<DigestCompanyLine> companies)
    {
        var text = new StringBuilder("POR EMPRESA\n");
        foreach (var c in companies)
        {
            text.Append(CultureInfo.InvariantCulture, $"- {c.Name}: conformidade {c.Totals.CompliancePercent}%, {c.Totals.Expired} vencidos, {c.Totals.Expiring} a vencer, {c.Totals.NeverExamined} sem exame\n");
        }

        return text.ToString();
    }

    private static string ItemsHtml(string title, string colour, IReadOnlyList<DigestItem> items, int more, bool expired)
    {
        if (items.Count == 0)
        {
            return string.Empty;
        }

        var rows = new StringBuilder();
        foreach (var item in items)
        {
            rows.Append(CultureInfo.InvariantCulture, $"""<tr><td style="{Cell}"><strong>{E(item.WorkerName)}</strong><br><span style="color:#6b7280;">{E(item.CompanyName)}</span></td><td style="{Cell}white-space:nowrap;">{Date(item.ValidUntil)}<br><span style="color:{colour};">{E(Deadline(item.DaysToExpiry, expired))}</span></td><td style="{Cell}">{E(Next(item))}</td></tr>""");
        }

        var tail = more > 0 ? $"""<p style="margin:6px 0 0 0;font-size:13px;color:#6b7280;">E mais {more}. Veja a lista completa no sistema.</p>""" : string.Empty;
        return $"""
            <p style="margin:0 0 8px 0;font-size:15px;font-weight:700;color:{colour};">{E(title)} ({items.Count + more})</p>
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">
              <tr><th style="{Head}">Colaborador</th><th style="{Head}">Válido até</th><th style="{Head}">Próximo exame</th></tr>
              {rows}
            </table>
            {tail}
            <div style="height:24px;line-height:24px;">&nbsp;</div>
            """;
    }

    private static string ItemsText(string title, IReadOnlyList<DigestItem> items, int more, bool expired)
    {
        if (items.Count == 0)
        {
            return string.Empty;
        }

        var text = new StringBuilder().Append(CultureInfo.InvariantCulture, $"{title} ({items.Count + more})\n");
        foreach (var item in items)
        {
            text.Append(CultureInfo.InvariantCulture, $"- {item.WorkerName} ({item.CompanyName}): válido até {Date(item.ValidUntil)}, {Deadline(item.DaysToExpiry, expired).ToLowerInvariant()}. {Next(item)}\n");
        }

        if (more > 0)
        {
            text.Append(CultureInfo.InvariantCulture, $"E mais {more}. Veja a lista completa no sistema.\n");
        }

        return text.ToString();
    }

    private static string Deadline(int days, bool expired) => expired
        ? (days == -1 ? "Vencido há 1 dia" : $"Vencido há {-days} dias")
        : days switch { 0 => "Vence hoje", 1 => "Vence amanhã", _ => $"Vence em {days} dias" };

    private static string Next(DigestItem item) =>
        item.NextScheduledFor is { } at
            ? $"Marcado para {at.ToOffset(TimeSpan.FromHours(1)).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)}"
            : item.HasPendingRequest ? "Pedido, a aguardar marcação" : "Por pedir";

    private static string Date(DateOnly date) => date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    private static string E(string value) => WebUtility.HtmlEncode(value);

    private Uri? AppUri() =>
        Uri.TryCreate(options.AppUrl, UriKind.Absolute, out var app) && app.Scheme is "https" or "http"
            ? new Uri(app.ToString().TrimEnd('/') + "/")
            : null;

    private string ButtonHtml(string label)
    {
        if (AppUri() is not { } app)
        {
            return string.Empty;
        }

        var url = WebUtility.HtmlEncode(new Uri(app, "vigilancia").ToString());
        return $"""
            <table role="presentation" cellpadding="0" cellspacing="0" border="0" style="margin:8px 0;">
              <tr>
                <td style="background-color:#0f766e;border-radius:8px;">
                  <a href="{url}" style="display:inline-block;padding:12px 28px;font-size:15px;font-weight:600;color:#ffffff;text-decoration:none;">{WebUtility.HtmlEncode(label)}</a>
                </td>
              </tr>
            </table>
            """;
    }
}
