using System.Globalization;
using System.Text;

namespace Previta.Application.Reports;

/// <summary>Ficheiro descarregável de um relatório.</summary>
public sealed record ReportFile(string FileName, string ContentType, byte[] Content);

/// <summary>
/// CSV para abrir directamente no Excel em português: separador ";", UTF-8 com BOM e quebras CRLF. Os valores que
/// começam por =, +, - ou @ levam um apóstrofo à frente para a folha de cálculo não os executar como fórmula.
/// </summary>
internal sealed class CsvTable
{
    public const string ContentType = "text/csv; charset=utf-8";
    private const char Separator = ';';

    private readonly StringBuilder _text = new();

    public CsvTable(params string[] header) => Row(header);

    public CsvTable Row(params string?[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        for (var i = 0; i < values.Length; i++)
        {
            if (i > 0)
            {
                _text.Append(Separator);
            }

            _text.Append(Escape(values[i]));
        }

        _text.Append("\r\n");
        return this;
    }

    public byte[] ToBytes() => [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(_text.ToString())];

    public static string Date(DateOnly? value) => value?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? string.Empty;

    public static string Date(DateTimeOffset? value) => value?.UtcDateTime.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? string.Empty;

    public static string DateTime(DateTimeOffset? value) => value?.UtcDateTime.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) ?? string.Empty;

    private static string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        if (value[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            value = "'" + value;
        }

        return value.IndexOfAny([Separator, '"', '\r', '\n']) >= 0
            ? "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\""
            : value;
    }
}
