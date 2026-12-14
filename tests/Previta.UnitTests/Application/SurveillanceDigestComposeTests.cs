using Previta.Application.Clinical.Surveillance.Digest;
using Previta.Application.Clinical.Surveillance.Ports;
using Previta.Domain.Clinical.Exams;

namespace Previta.UnitTests.Application;

public sealed class SurveillanceDigestComposeTests
{
    private static readonly DateOnly Today = new(2026, 12, 16);
    private static readonly DigestRecipient Hr = new(Guid.NewGuid(), "rh@a.test", "RH", []);

    [Theory]
    [InlineData("2026-12-14", "2026-12-14")]
    [InlineData("2026-12-16", "2026-12-14")]
    [InlineData("2026-12-20", "2026-12-14")]
    [InlineData("2026-12-21", "2026-12-21")]
    public void Semana_comeca_a_segunda_feira(string day, string monday) =>
        Assert.Equal(DateOnly.Parse(monday, System.Globalization.CultureInfo.InvariantCulture), SurveillanceDigest.WeekOf(DateOnly.Parse(day, System.Globalization.CultureInfo.InvariantCulture)));

    [Fact]
    public void Sem_nada_a_reportar_nao_envia()
    {
        var workers = new[] { Worker("A", "Ana", Today.AddDays(90)) };

        Assert.Null(SendSurveillanceDigests.Compose(Hr, "Clínica", workers, Today));
    }

    [Fact]
    public void Junta_vencidos_e_a_vencer_por_data_e_empresas_pela_pior_conformidade()
    {
        var workers = new[]
        {
            Worker("A", "Ana", Today.AddDays(90)),
            Worker("A", "Bruno", Today.AddDays(-3)),
            Worker("A", "Carla", Today.AddDays(-10)),
            Worker("B", "Dina", Today.AddDays(5)),
            Worker("B", "Eva", null, examined: false),
        };

        var email = SendSurveillanceDigests.Compose(Hr, "Clínica", workers, Today)!;

        Assert.Equal(new DigestTotals(5, 2, 1, 1, 40), email.Totals);
        Assert.Equal(["Carla", "Bruno"], email.Expired.Select(i => i.WorkerName));
        Assert.Equal(-10, email.Expired[0].DaysToExpiry);
        Assert.Equal(5, Assert.Single(email.Expiring).DaysToExpiry);
        Assert.Equal(["A", "B"], email.Companies.Select(c => c.Name));
        Assert.Equal(33, email.Companies[0].Totals.CompliancePercent);
        Assert.Equal(0, email.MoreExpired);
    }

    [Fact]
    public void Lista_no_maximo_trinta_e_conta_o_resto()
    {
        var workers = Enumerable.Range(0, 35).Select(i => Worker("A", $"T{i:00}", Today.AddDays(-1 - i))).ToList();

        var email = SendSurveillanceDigests.Compose(Hr, "Clínica", workers, Today)!;

        Assert.Equal(SendSurveillanceDigests.MaxItems, email.Expired.Count);
        Assert.Equal(5, email.MoreExpired);
        Assert.Equal("T34", email.Expired[0].WorkerName);
    }

    private static DigestWorker Worker(string company, string name, DateOnly? validUntil, bool examined = true) =>
        new(Guid.Empty, company, name, null, null, examined, validUntil, null, false);
}
