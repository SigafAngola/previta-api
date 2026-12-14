using Microsoft.Extensions.Logging.Abstractions;
using Previta.Application.Identity;
using Previta.Application.Identity.Ports;
using Previta.Infrastructure.Email;
using Previta.Infrastructure.Identity;

namespace Previta.UnitTests.Infrastructure;

public sealed class EmailTests
{
    private static readonly EmailOptions Options = new()
    {
        FromAddress = "nao-responder@previta.ao",
        AppUrl = "https://app.previta.ao",
        SupportEmail = "suporte@previta.ao",
    };

    [Fact]
    public void Codigo_OTP_tem_o_tamanho_pedido_e_o_hash_depende_do_pedido()
    {
        var factory = new OneTimeCodeFactory();
        var id = Guid.CreateVersion7();

        var (code, hash) = factory.Create(id, 6);

        Assert.Matches("^[0-9]{6}$", code);
        Assert.Equal(hash, factory.Hash(id, code));
        Assert.NotEqual(hash, factory.Hash(Guid.CreateVersion7(), code));
        Assert.Equal(32, hash.Length);
    }

    [Fact]
    public async Task Email_de_codigo_tem_layout_codigo_e_nome_codificado_em_html()
    {
        var (queue, emails) = CreateEmails();

        await emails.SendPasswordResetCodeAsync(new PasswordResetCodeEmail("ana@previta.ao", "Ana <script>", "042917", TimeSpan.FromMinutes(10)), CancellationToken.None);

        Assert.True(queue.Reader.TryRead(out var message));
        Assert.Equal("ana@previta.ao", message.To);
        Assert.DoesNotContain("042917", message.Subject, StringComparison.Ordinal);
        Assert.Contains("042917", message.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("042917", message.TextBody, StringComparison.Ordinal);
        Assert.Contains("Ana &lt;script&gt;", message.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>", message.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("10 minutos", message.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("suporte@previta.ao", message.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("app.previta.ao", message.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("{{", message.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("{{", message.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Email_de_password_alterada_mostra_a_hora_de_Angola()
    {
        var (queue, emails) = CreateEmails();

        await emails.SendPasswordChangedAsync(new PasswordChangedEmail("ana@previta.ao", "Ana", new DateTimeOffset(2026, 12, 13, 9, 30, 0, TimeSpan.Zero)), CancellationToken.None);

        Assert.True(queue.Reader.TryRead(out var message));
        Assert.Contains("13/12/2026 às 10:30", message.TextBody, StringComparison.Ordinal);
        Assert.Contains("13/12/2026 &#224;s 10:30", message.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("{{", message.HtmlBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Dispatcher_tenta_de_novo_e_desiste_sem_lancar_excepcao()
    {
        var transport = new FailingTransport();
        var dispatcher = new EmailDispatcher(new EmailQueue(NullLogger<EmailQueue>.Instance), transport, NullLogger<EmailDispatcher>.Instance) { RetryBaseDelay = TimeSpan.Zero };

        await dispatcher.SendWithRetryAsync(new EmailMessage("a@b.ao", null, "s", "<p>h</p>", "t", "teste"), CancellationToken.None);

        Assert.Equal(EmailDispatcher.MaxAttempts, transport.Calls);
    }

    [Theory]
    [InlineData("carlos@exemplo.ao", "c***@exemplo.ao")]
    [InlineData("sem-arroba", "***")]
    public void Destinatario_e_mascarado_nos_logs(string email, string expected) =>
        Assert.Equal(expected, EmailMasking.Mask(email));

    private static (EmailQueue Queue, IdentityEmails Emails) CreateEmails()
    {
        var queue = new EmailQueue(NullLogger<EmailQueue>.Instance);
        var clock = new FixedClock(new DateTimeOffset(2026, 12, 13, 0, 0, 0, TimeSpan.Zero));
        return (queue, new IdentityEmails(queue, new EmailTemplateRenderer(), Options, clock));
    }

    private sealed class FailingTransport : IEmailTransport
    {
        public int Calls { get; private set; }

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            Calls++;
            throw new InvalidOperationException("SMTP em baixo");
        }
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
