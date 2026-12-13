using System.Collections.Concurrent;
using System.Net;
using System.Text.RegularExpressions;

namespace Previta.Infrastructure.Email;

/// <summary>
/// Templates de email embutidos na assembly (pasta Email/Templates). Cada email tem um conteúdo HTML e um de texto;
/// o HTML é inserido no layout comum (<c>_layout.html</c>).
/// <para>
/// Marcadores <c>{{nome}}</c> são substituídos com codificação HTML no HTML; os terminados em <c>Html</c> entram sem
/// codificação e só podem vir do próprio código. Um marcador sem valor é um erro (apanhado nos testes).
/// </para>
/// </summary>
internal sealed partial class EmailTemplateRenderer
{
    private const string ResourcePrefix = "Previta.Infrastructure.Email.Templates.";

    private readonly ConcurrentDictionary<string, string> _cache = new(StringComparer.Ordinal);

    public (string Html, string Text) Render(string template, string subject, string preheader, IReadOnlyDictionary<string, string> values, EmailLayoutValues layout)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(layout);

        var contentHtml = Fill(Load(template + ".html"), values, html: true);
        var text = Fill(Load(template + ".txt"), values, html: false);

        var layoutValues = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["subject"] = subject,
            ["preheader"] = preheader,
            ["productName"] = layout.ProductName,
            ["year"] = layout.Year.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["contentHtml"] = contentHtml,
            ["footerLinksHtml"] = FooterLinks(layout),
        };

        var html = Fill(Load("_layout.html"), layoutValues, html: true);
        var textFooter = $"\n\n--\n{layout.ProductName} · Prevenir hoje. Proteger o futuro.\nEste email foi enviado automaticamente. Não responda a esta mensagem.";
        return (html, text.TrimEnd() + textFooter);
    }

    private static string FooterLinks(EmailLayoutValues layout)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(layout.AppUrl) && Uri.TryCreate(layout.AppUrl, UriKind.Absolute, out var app) && app.Scheme is "https" or "http")
        {
            var url = WebUtility.HtmlEncode(app.ToString());
            parts.Add($"<a href=\"{url}\" style=\"color:#0f766e;text-decoration:none;\">{WebUtility.HtmlEncode(app.Host)}</a>");
        }

        if (!string.IsNullOrWhiteSpace(layout.SupportEmail))
        {
            var mail = WebUtility.HtmlEncode(layout.SupportEmail);
            parts.Add($"Suporte: <a href=\"mailto:{mail}\" style=\"color:#0f766e;text-decoration:none;\">{mail}</a>");
        }

        return string.Join(" &nbsp;·&nbsp; ", parts);
    }

    private static string Fill(string template, IReadOnlyDictionary<string, string> values, bool html) =>
        Placeholder().Replace(template, match =>
        {
            var key = match.Groups[1].Value;
            if (!values.TryGetValue(key, out var value))
            {
                throw new InvalidOperationException($"O template de email usa o marcador '{key}' sem valor.");
            }

            return html && !key.EndsWith("Html", StringComparison.Ordinal) ? WebUtility.HtmlEncode(value) : value;
        });

    private string Load(string name) => _cache.GetOrAdd(name, static n =>
    {
        using var stream = typeof(EmailTemplateRenderer).Assembly.GetManifestResourceStream(ResourcePrefix + n)
            ?? throw new InvalidOperationException($"Template de email '{n}' não encontrado.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    });

    [GeneratedRegex(@"\{\{\s*([A-Za-z][A-Za-z0-9]*)\s*\}\}", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Placeholder();
}

internal sealed record EmailLayoutValues(string ProductName, string? AppUrl, string? SupportEmail, int Year);
