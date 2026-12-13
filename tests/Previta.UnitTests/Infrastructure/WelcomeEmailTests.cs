using Microsoft.Extensions.Logging.Abstractions;
using Previta.Application.Platform.Onboarding;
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
    public async Task Boas_vindas_da_empresa_mostra_adesao_em_kwanzas_e_codifica_html()
    {
        var (queue, emails) = Create();

        await emails.SendCompanyWelcomeAsync(
            new CompanyWelcomeEmail("rh@empresa.ao", "Ana", "Empresa <b>X</b>", "5417000001", 120, new DateOnly(2026, 12, 13), new DateOnly(2027, 12, 12), 200_000m, 1_500m, 380_000m, "AOA"),
            CancellationToken.None);

        Assert.True(queue.Reader.TryRead(out var message));
        Assert.Equal("company_welcome", message.Category);
        Assert.Contains("200 000,00 Kz", message.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("380 000,00 Kz", message.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("180 000,00 Kz", message.TextBody, StringComparison.Ordinal);
        Assert.Contains("12/12/2027", message.TextBody, StringComparison.Ordinal);
        Assert.Contains("Empresa &lt;b&gt;X&lt;/b&gt;", message.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>X</b>", message.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("href=\"https://app.previta.ao/\"", message.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("{{", message.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("{{", message.TextBody, StringComparison.Ordinal);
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
