using Previta.Domain.Clinical.Exams;

namespace Previta.UnitTests.Domain;

public sealed class SurveillanceTests
{
    private static readonly DateOnly Today = new(2026, 12, 14);

    [Theory]
    [InlineData(false, null, SurveillanceStatus.NeverExamined)]
    [InlineData(true, null, SurveillanceStatus.Valid)]
    [InlineData(true, -1, SurveillanceStatus.Expired)]
    [InlineData(true, 0, SurveillanceStatus.Expiring)]
    [InlineData(true, 30, SurveillanceStatus.Expiring)]
    [InlineData(true, 31, SurveillanceStatus.Valid)]
    public void Situacao_pelo_ultimo_exame(bool examined, int? validInDays, SurveillanceStatus expected)
    {
        DateOnly? validUntil = validInDays is { } days ? Today.AddDays(days) : null;

        Assert.Equal(expected, Surveillance.StatusOf(examined, validUntil, Today));
    }

    [Theory]
    [InlineData(Aptitude.Fit, ExamOutcome.Approved)]
    [InlineData(Aptitude.FitWithRestrictions, ExamOutcome.Approved)]
    [InlineData(Aptitude.TemporarilyUnfit, ExamOutcome.Failed)]
    [InlineData(Aptitude.Unfit, ExamOutcome.Failed)]
    public void Aprovado_ou_reprovado(Aptitude aptitude, ExamOutcome expected) =>
        Assert.Equal(expected, Surveillance.OutcomeOf(aptitude));

    [Fact]
    public void Conformidade_conta_vencidos_e_sem_exame()
    {
        Assert.Null(Surveillance.OutcomeOf(null));
        Assert.True(Surveillance.IsCompliant(SurveillanceStatus.Expiring));
        Assert.False(Surveillance.IsCompliant(SurveillanceStatus.Expired));
        Assert.False(Surveillance.IsCompliant(SurveillanceStatus.NeverExamined));
        Assert.Equal(70, Surveillance.CompliancePercent(10, 1, 2));
        Assert.Equal(99, Surveillance.CompliancePercent(200, 1, 0));
        Assert.Equal(100, Surveillance.CompliancePercent(0, 0, 0));
    }
}
