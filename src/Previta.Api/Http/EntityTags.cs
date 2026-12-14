using System.Globalization;

namespace Previta.Api.Http;

/// <summary>
/// Concorrência optimista por HTTP (ADR-016): o ETag é a versão do agregado; o If-Match envia-a de volta.
/// </summary>
internal static class EntityTags
{
    /// <summary>Valor que nunca coincide com uma versão real: um If-Match ilegível responde 412, não ignora a verificação.</summary>
    private const long Unreadable = long.MinValue;

    /// <summary>
    /// Versão esperada a partir do If-Match. Sem header (ou <c>*</c>) devolve null e a alteração não é condicional.
    /// Aceita <c>"N"</c> e <c>W/"N"</c>.
    /// </summary>
    public static long? ExpectedVersion(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var header = request.Headers.IfMatch.ToString().Trim();
        if (header.Length == 0 || header == "*")
        {
            return null;
        }

        var tag = header.StartsWith("W/", StringComparison.Ordinal) ? header[2..] : header;
        if (tag.Length < 3 || tag[0] != '"' || tag[^1] != '"')
        {
            return Unreadable;
        }

        return long.TryParse(tag.AsSpan(1, tag.Length - 2), NumberStyles.None, CultureInfo.InvariantCulture, out var version)
            ? version
            : Unreadable;
    }

    /// <summary>200 com o corpo e o ETag da versão actual.</summary>
    public static IResult OkWithTag<T>(HttpContext http, T value, long version)
    {
        ArgumentNullException.ThrowIfNull(http);
        http.Response.Headers.ETag = $"\"{version.ToString(CultureInfo.InvariantCulture)}\"";
        return Results.Ok(value);
    }
}
