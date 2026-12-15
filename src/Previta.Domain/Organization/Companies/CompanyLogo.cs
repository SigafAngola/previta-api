using Previta.Domain.Common;

namespace Previta.Domain.Organization.Companies;

/// <summary>
/// Logotipo da empresa. O tipo é deduzido da assinatura do ficheiro (nunca do Content-Type enviado);
/// SVG não é aceite porque pode conter script. Fica na base de dados até existir object storage (ADR-010).
/// </summary>
public sealed class CompanyLogo : ITenantOwned
{
    public const int MaxBytes = 1024 * 1024;

    private CompanyLogo(Guid companyId, Guid tenantId, string contentType, byte[] content)
    {
        CompanyId = companyId;
        TenantId = tenantId;
        ContentType = contentType;
        Content = content;
    }

    private CompanyLogo()
    {
        ContentType = string.Empty;
        Content = [];
    }

    public Guid CompanyId { get; private set; }

    public Guid TenantId { get; private set; }

    public string ContentType { get; private set; }

    public byte[] Content { get; private set; }

    public static Result<CompanyLogo> Create(Company company, byte[]? content)
    {
        ArgumentNullException.ThrowIfNull(company);

        var type = Validate(content);
        if (type.IsFailure)
        {
            return type.Error;
        }

        company.MarkLogoUploaded();
        return new CompanyLogo(company.Id, company.TenantId, type.Value, content!);
    }

    /// <summary>Troca a imagem, com as mesmas regras do carregamento.</summary>
    public Result Replace(byte[]? content)
    {
        var type = Validate(content);
        if (type.IsFailure)
        {
            return Result.Failure(type.Error);
        }

        ContentType = type.Value;
        Content = content!;
        return Result.Success();
    }

    private static Result<string> Validate(byte[]? content)
    {
        if (content is null || content.Length == 0)
        {
            return CompanyErrors.LogoRequired;
        }

        if (content.Length > MaxBytes)
        {
            return CompanyErrors.LogoInvalid;
        }

        if (DetectImageType(content) is not { } type)
        {
            return CompanyErrors.LogoInvalid;
        }

        return type;
    }

    public static string? DetectImageType(ReadOnlySpan<byte> data)
    {
        ReadOnlySpan<byte> png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        if (data.StartsWith(png))
        {
            return "image/png";
        }

        if (data.Length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF)
        {
            return "image/jpeg";
        }

        if (data.Length >= 12 && data[..4].SequenceEqual("RIFF"u8) && data[8..12].SequenceEqual("WEBP"u8))
        {
            return "image/webp";
        }

        return null;
    }
}
