namespace Previta.Infrastructure.Email;

/// <summary>
/// Logótipo PreVita (versão para fundo escuro) embutido na assembly. O layout dos emails refere-o por
/// <c>cid:previta-logo</c> e o envio SMTP junta-o à mensagem como imagem inline: aparece sem o cliente de email
/// ter de descarregar imagens externas (que muitos bloqueiam por omissão).
/// </summary>
internal static class EmailBrand
{
    public const string LogoContentId = "previta-logo";
    public const string LogoFileName = "previta-logo.png";

    private const string LogoResource = "Previta.Infrastructure.Email.Templates.previta-logo.png";

    private static readonly Lazy<byte[]> Logo = new(LoadLogo);

    public static byte[] LogoPng => Logo.Value;

    /// <summary>Só os emails cujo HTML usa o logótipo o levam anexado.</summary>
    public static bool UsesLogo(string html) => html.Contains("cid:" + LogoContentId, StringComparison.Ordinal);

    private static byte[] LoadLogo()
    {
        using var stream = typeof(EmailBrand).Assembly.GetManifestResourceStream(LogoResource)
            ?? throw new InvalidOperationException($"Recurso de email em falta: {LogoResource}.");
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}
