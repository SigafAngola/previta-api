using Microsoft.Extensions.Logging.Abstractions;
using Previta.Application.Platform.Onboarding.Ports;
using Previta.Infrastructure.Email;

namespace Previta.UnitTests.Infrastructure;

public sealed class WelcomeEmailTests
{
    private static readonly EmailOptions Options = new()
    {
        FromAddress = "nao-responder@previta.ao",
        AppUrl = "https://app.previta.ao",
        SupportEmail = "suporte@previta.ao",
    };

    [Fact]
    public async Task Boas_vindas_da_empresa_mostra_limite_e_licenca_sem_valores_e_codifica_html()
    {
        var (queue, emails) = Create();

        await emails.SendCompanyWelcomeAsync(
            new CompanyWelcomeEmail("rh@empresa.ao", "Ana", "Empresa <b>X</b>", "5417000001", 1_200, new DateOnly(2026, 12, 13), new DateOnly(2027, 12, 12)),
            CancellationToken.None);

        Assert.True(queue.Reader.TryRead(out var message));
        Assert.Equal("company_welcome", message.Category);
        Assert.Contains("1 200", message.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("13/12/2026 a 12/12/2027", message.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("13/12/2026 a 12/12/2027", message.TextBody, StringComparison.Ordinal);
        foreach (var body in new[] { message.HtmlBody, message.TextBody })
        {
            Assert.DoesNotContain("Kz", body, StringComparison.Ordinal);
            Assert.DoesNotContain("factura", body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("cobran", body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("{{", body, StringComparison.Ordinal);
        }

        Assert.Contains("src=\"cid:previta-logo\"", message.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("Empresa &lt;b&gt;X&lt;/b&gt;", message.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>X</b>", message.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("href=\"https://app.previta.ao/\"", message.HtmlBody, StringComparison.Ordinal);
    }

    [Fact]
    public void Logotipo_do_email_esta_embutido_e_e_png()
    {
        Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], EmailBrand.LogoPng.Take(4));
        Assert.True(EmailBrand.UsesLogo("<img src=\"cid:previta-logo\">"));
        Assert.False(EmailBrand.UsesLogo("<p>sem logo</p>"));
    }

    [Theory]
    [InlineData(true, "a sua conta está pronta")]
    [InlineData(false, "Tem acesso a")]
    public async Task Boas_vindas_do_utilizador_nunca_inclui_password(bool isNew, string subjectPart)
    {
        var (queue, emails) = Create();

        await emails.SendUserWelcomeAsync(new UserWelcomeEmail("medico@clinica.ao", "Dr. João", "Clínica Luanda", ["OCCUPATIONAL_DOCTOR", "AUDITOR"], isNew), CancellationToken.None);

        Assert.True(queue.Reader.TryRead(out var message));
        Assert.Equal("user_welcome", message.Category);
        Assert.Contains(subjectPart, message.Subject, StringComparison.Ordinal);
        Assert.Contains("Médico do trabalho, Auditor", message.TextBody, StringComparison.Ordinal);
        Assert.Contains("Clínica Luanda", message.TextBody, StringComparison.Ordinal);
        Assert.Contains("Esqueci-me da password", message.TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain("{{", message.HtmlBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sem_AppUrl_nao_ha_botao()
    {
        var queue = new EmailQueue(NullLogger<EmailQueue>.Instance);
        var emails = new WelcomeEmails(queue, new EmailTemplateRenderer(), new EmailOptions(), TimeProvider.System);

        await emails.SendUserWelcomeAsync(new UserWelcomeEmail("a@b.ao", "A", "T", ["EMPLOYEE"], true), CancellationToken.None);

        Assert.True(queue.Reader.TryRead(out var message));
        Assert.DoesNotContain("Entrar no", message.HtmlBody, StringComparison.Ordinal);
    }

    private static (EmailQueue Queue, WelcomeEmails Emails) Create()
    {
        var queue = new EmailQueue(NullLogger<EmailQueue>.Instance);
        return (queue, new WelcomeEmails(queue, new EmailTemplateRenderer(), Options, TimeProvider.System));
    }
}
