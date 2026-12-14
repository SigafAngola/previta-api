using System.Text;
using Previta.Application.Reports;

namespace Previta.UnitTests.Application;

public sealed class CsvTableTests
{
    [Fact]
    public void Escreve_csv_para_excel_com_aspas_e_sem_formulas()
    {
        var bytes = new CsvTable("Nome", "Nota")
            .Row("Ana; Silva", "diz \"olá\"")
            .Row("=HYPERLINK(\"x\")", null)
            .Row("-5", "+1")
            .ToBytes();

        Assert.Equal(Encoding.UTF8.GetPreamble(), bytes[..3]);
        var text = Encoding.UTF8.GetString(bytes[3..]);
        Assert.Equal(
            "Nome;Nota\r\n"
            + "\"Ana; Silva\";\"diz \"\"olá\"\"\"\r\n"
            + "\"'=HYPERLINK(\"\"x\"\")\";\r\n"
            + "'-5;'+1\r\n",
            text);
    }
}
