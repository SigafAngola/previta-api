using System.Globalization;
using System.Text;
using Previta.Domain.Clinical.Exams;

namespace Previta.Infrastructure.Seeding;

/// <summary>Ficha de aptidão demonstrativa em PDF, sem valor legal nem assinatura electrónica.</summary>
internal static class DemoPdf
{
    public static byte[] AptitudeCertificate(
        Guid examId,
        string workerName,
        string? documentNumber,
        string? jobTitle,
        string companyName,
        string examKind,
        Aptitude aptitude,
        string? restrictions,
        string? recommendations,
        DateTime examDate,
        DateOnly? validUntil)
    {
        var (label, color, summary) = aptitude switch
        {
            Aptitude.Fit => ("Apto", "0.08 0.48 0.34", "Apto para o exercício da função."),
            Aptitude.FitWithRestrictions => ("Apto com restrições", "0.62 0.39 0.04", "Apto para o exercício da função, com as restrições abaixo."),
            Aptitude.TemporarilyUnfit => ("Inapto temporariamente", "0.68 0.27 0.08", "Inapto temporariamente. Requer reavaliação."),
            _ => ("Inapto", "0.67 0.16 0.18", "Inapto para o exercício da função."),
        };

        var content = new StringBuilder();
        Rect(content, 0, 765, 595, 77, "0.04 0.29 0.28", null);
        Text(content, "PREVITA", 46, 805, 22, "F2", "1 1 1");
        Text(content, "SAÚDE OCUPACIONAL  |  MEDICINA DO TRABALHO", 47, 785, 9, "F1", "0.88 0.96 0.94");
        Text(content, "ANGOLA", 495, 803, 9, "F2", "1 1 1");

        Text(content, "FICHA DE APTIDÃO OCUPACIONAL", 48, 732, 18, "F2", "0.08 0.16 0.18");
        Text(content, "Certificado de avaliação de saúde no trabalho", 48, 715, 9, "F1", "0.35 0.42 0.43");
        Text(content, $"REFERÊNCIA  {examId.ToString("N", CultureInfo.InvariantCulture)[..12].ToUpperInvariant()}", 48, 691, 8, "F2", "0.30 0.38 0.39");
        Text(content, $"EMITIDA EM  {examDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}", 408, 691, 8, "F2", "0.30 0.38 0.39");
        Line(content, 48, 679, 547, 679, "0.82 0.87 0.86", 0.8);

        SectionTitle(content, "01", "IDENTIFICAÇÃO DO TRABALHADOR", 655);
        Rect(content, 48, 550, 499, 91, "0.97 0.98 0.98", "0.86 0.90 0.89");
        Field(content, "NOME COMPLETO", workerName, 64, 619, 466, 40);
        Field(content, "DOCUMENTO DE IDENTIFICAÇÃO", documentNumber ?? "Não indicado", 64, 584, 220, 14);
        Field(content, "FUNÇÃO", jobTitle ?? "Não indicada", 310, 584, 220, 14);
        Field(content, "ENTIDADE EMPREGADORA", companyName, 64, 562, 466, 14);

        SectionTitle(content, "02", "DADOS DO EXAME", 525);
        Rect(content, 48, 474, 499, 39, "1 1 1", "0.86 0.90 0.89");
        Field(content, "TIPO DE EXAME", examKind, 64, 497, 265, 14);
        Field(content, "DATA DA AVALIAÇÃO", examDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), 344, 497, 185, 14);

        SectionTitle(content, "03", "PARECER DE APTIDÃO", 449);
        Rect(content, 48, 385, 499, 48, "0.97 0.98 0.98", color);
        Rect(content, 48, 385, 5, 48, color, null);
        Text(content, label.ToUpperInvariant(), 66, 412, 12, "F2", color);
        Text(content, summary, 66, 396, 9, "F1", "0.20 0.28 0.29");

        SectionTitle(content, "04", "RESTRIÇÕES E RECOMENDAÇÕES", 359);
        Rect(content, 48, 268, 499, 75, "1 1 1", "0.86 0.90 0.89");
        Text(content, "RESTRIÇÕES", 64, 324, 8, "F2", "0.35 0.42 0.43");
        Paragraph(content, restrictions ?? "Sem restrições registadas.", 64, 308, 9, 68, 3, "0.10 0.16 0.17");
        Text(content, "RECOMENDAÇÕES", 64, 286, 8, "F2", "0.35 0.42 0.43");
        Paragraph(content, recommendations ?? "Sem recomendações adicionais.", 174, 286, 9, 65, 1, "0.10 0.16 0.17");

        Rect(content, 48, 220, 499, 31, "0.92 0.97 0.96", "0.82 0.90 0.88");
        Text(content, "VALIDADE DA APTIDÃO", 64, 232, 8, "F2", "0.20 0.34 0.32");
        Text(content, validUntil?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? "Não definida", 410, 230, 10, "F2", "0.08 0.29 0.28");

        Line(content, 64, 151, 252, 151, "0.43 0.49 0.49", 0.8);
        Text(content, "Assinatura e carimbo do médico do trabalho", 64, 137, 8, "F1", "0.27 0.34 0.35");
        Text(content, "Médico responsável", 64, 124, 8, "F2", "0.18 0.25 0.26");
        Line(content, 322, 151, 510, 151, "0.43 0.49 0.49", 0.8);
        Text(content, "Data", 322, 137, 8, "F1", "0.27 0.34 0.35");

        Line(content, 48, 77, 547, 77, "0.82 0.87 0.86", 0.8);
        Text(content, "DOCUMENTO DE DEMONSTRAÇÃO — SEM VALOR LEGAL", 48, 59, 8, "F2", "0.55 0.23 0.16");
        Text(content, "Este modelo não substitui uma ficha clínica emitida, assinada e validada por profissional habilitado.", 48, 44, 7, "F1", "0.35 0.42 0.43");
        Text(content, "PREVITA  ·  SAÚDE OCUPACIONAL", 414, 27, 7, "F2", "0.35 0.42 0.43");

        return Build(content.ToString());
    }

    private static void SectionTitle(StringBuilder content, string number, string title, int y)
    {
        Text(content, number, 48, y, 8, "F2", "0.04 0.48 0.43");
        Text(content, title, 69, y, 9, "F2", "0.12 0.20 0.21");
    }

    private static void Field(StringBuilder content, string label, string value, int x, int y, int maxWidth, int maxLines)
    {
        Text(content, label, x, y, 7, "F2", "0.39 0.47 0.47");
        Paragraph(content, value, x, y - 13, 9, Math.Max(12, maxWidth / 5), maxLines, "0.10 0.16 0.17");
    }

    private static void Paragraph(StringBuilder content, string text, int x, int y, int size, int maxCharacters, int maxLines, string color)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var line = new StringBuilder();
        var lineNumber = 0;
        foreach (var word in words)
        {
            if (line.Length > 0 && line.Length + word.Length + 1 > maxCharacters)
            {
                Text(content, line.ToString(), x, y - lineNumber * (size + 3), size, "F1", color);
                line.Clear();
                lineNumber++;
                if (lineNumber >= maxLines)
                {
                    return;
                }
            }

            if (line.Length > 0)
            {
                line.Append(' ');
            }
            line.Append(word);
        }

        if (line.Length > 0 && lineNumber < maxLines)
        {
            Text(content, line.ToString(), x, y - lineNumber * (size + 3), size, "F1", color);
        }
    }

    private static void Text(StringBuilder content, string value, int x, int y, int size, string font, string color) =>
        content.Append(CultureInfo.InvariantCulture, $"BT /{font} {size} Tf {color} rg 1 0 0 1 {x} {y} Tm ({Escape(value)}) Tj ET\n");

    private static void Rect(StringBuilder content, int x, int y, int width, int height, string fill, string? stroke)
    {
        content.Append(CultureInfo.InvariantCulture, $"{fill} rg\n");
        if (stroke is not null)
        {
            content.Append(CultureInfo.InvariantCulture, $"{stroke} RG 0.7 w\n");
        }
        content.Append(CultureInfo.InvariantCulture, $"{x} {y} {width} {height} re ");
        content.Append(stroke is null ? "f\n" : "B\n");
    }

    private static void Line(StringBuilder content, int x1, int y1, int x2, int y2, string color, double width) =>
        content.Append(CultureInfo.InvariantCulture, $"{color} RG {width.ToString(CultureInfo.InvariantCulture)} w {x1} {y1} m {x2} {y2} l S\n");

    private static byte[] Build(string stream)
    {
        string[] objects =
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 4 0 R /F2 5 0 R >> >> /Contents 6 0 R >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>",
            $"<< /Length {Encoding.ASCII.GetByteCount(stream)} >>\nstream\n{stream}endstream",
        ];

        var pdf = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        foreach (var (value, index) in objects.Select((value, index) => (value, index)))
        {
            offsets.Add(Encoding.ASCII.GetByteCount(pdf.ToString()));
            pdf.Append(CultureInfo.InvariantCulture, $"{index + 1} 0 obj\n{value}\nendobj\n");
        }

        var xref = Encoding.ASCII.GetByteCount(pdf.ToString());
        pdf.Append(CultureInfo.InvariantCulture, $"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets)
        {
            pdf.Append(CultureInfo.InvariantCulture, $"{offset:D10} 00000 n \n");
        }

        pdf.Append(CultureInfo.InvariantCulture, $"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return Encoding.ASCII.GetBytes(pdf.ToString());
    }

    private static string Escape(string value)
    {
        var escaped = new StringBuilder();
        foreach (var character in value.Normalize(NormalizationForm.FormC))
        {
            if (character is >= ' ' and <= '~')
            {
                if (character is '\\' or '(' or ')')
                {
                    escaped.Append('\\');
                }
                escaped.Append(character);
            }
            else if (character is >= '\u00A0' and <= '\u00FF')
            {
                escaped.Append('\\').Append(Convert.ToString(character, 8).PadLeft(3, '0'));
            }
            else if (character == '\n')
            {
                escaped.Append(' ');
            }
            else
            {
                escaped.Append('-');
            }
        }

        return escaped.ToString();
    }
}
