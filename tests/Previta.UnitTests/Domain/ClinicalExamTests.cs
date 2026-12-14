using Previta.Domain.Clinical.Exams;
using Previta.Domain.Clinical.ExamTypes;

namespace Previta.UnitTests.Domain;

/// <summary>Regras do exame de medicina do trabalho e do catálogo de exames complementares.</summary>
public sealed class ClinicalExamTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 13, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid Tenant = Guid.CreateVersion7();
    private static readonly Guid Doctor = Guid.CreateVersion7();

    private static ExamType Type(string name, Guid? tenant = null) => ExamType.Create(Guid.CreateVersion7(), tenant ?? Tenant, name, ExamTypeCategory.Functional).Value;

    private static OccupationalExam Exam(ExamKind kind = ExamKind.Periodic, params ExamType[] types) =>
        OccupationalExam.Request(
            Guid.CreateVersion7(), Tenant, Guid.CreateVersion7(), Guid.CreateVersion7(), kind, Guid.CreateVersion7(), null,
            types.Length == 0 ? [Type("Audiometria")] : types,
            Now).Value;

    private static DateOnly Days(int n) => DateOnly.FromDateTime(Now.UtcDateTime).AddDays(n);

    [Fact]
    public void Pedido_sem_data_fica_pedido_e_com_data_fica_agendado()
    {
        var exam = Exam();
        Assert.Equal(ExamStatus.Requested, exam.Status);
        Assert.IsType<ExamRequested>(Assert.Single(exam.DomainEvents));

        Assert.True(exam.Schedule(Now.AddDays(3), Now).IsSuccess);
        Assert.Equal(ExamStatus.Scheduled, exam.Status);
    }

    [Fact]
    public void Pedido_exige_exames_complementares_activos_do_mesmo_tenant()
    {
        var inactive = Type("Raio-X");
        inactive.Deactivate();

        Assert.Equal(OccupationalExamErrors.ItemsRequired, Request([]).Error);
        Assert.Equal(ExamTypeErrors.Inactive, Request([inactive]).Error);
        Assert.Equal(ExamTypeErrors.NotFound, Request([Type("Outro", Guid.CreateVersion7())]).Error);

        static Previta.Domain.Common.Result<OccupationalExam> Request(ExamType[] types) =>
            OccupationalExam.Request(Guid.CreateVersion7(), Tenant, Guid.CreateVersion7(), Guid.CreateVersion7(), ExamKind.Admission, Guid.CreateVersion7(), null, types, Now);
    }

    [Fact]
    public void Concluir_exige_todos_os_resultados()
    {
        var exam = Exam(ExamKind.Periodic, Type("Audiometria"), Type("Espirometria"));
        var items = exam.Items.Select(i => i.Id).ToList();
        exam.RecordResult(items[0], ExamItemOutcome.Normal, null, null, Doctor, Now);

        Assert.Equal(OccupationalExamErrors.ResultsPending, exam.Complete(Aptitude.Fit, null, null, null, Days(365), Doctor, Now).Error);

        exam.RecordResult(items[1], ExamItemOutcome.Altered, "Obstrução ligeira", Now.AddHours(-1), Doctor, Now);
        Assert.True(exam.Complete(Aptitude.Fit, "Sem queixas", null, null, Days(365), Doctor, Now).IsSuccess);
        Assert.Equal(ExamStatus.Completed, exam.Status);
        Assert.Contains(exam.DomainEvents, e => e is ExamCompleted { Aptitude: Aptitude.Fit });
    }

    [Theory]
    [InlineData(Aptitude.FitWithRestrictions, null, 365, "CLINICAL.EXAM.RESTRICTIONS_REQUIRED")]
    [InlineData(Aptitude.Fit, null, null, "CLINICAL.EXAM.VALIDITY_REQUIRED")]
    [InlineData(Aptitude.Fit, null, 0, "CLINICAL.EXAM.VALIDITY_IN_PAST")]
    public void Aptidao_valida_restricoes_e_validade(Aptitude aptitude, string? restrictions, int? validDays, string code)
    {
        var exam = Exam();
        exam.RecordResult(exam.Items[0].Id, ExamItemOutcome.Normal, null, null, Doctor, Now);

        var result = exam.Complete(aptitude, null, restrictions, null, validDays is { } d ? Days(d) : null, Doctor, Now);

        Assert.Equal(code, result.Error!.Code);
    }

    [Fact]
    public void Exame_de_saida_e_inapto_nao_precisam_de_validade()
    {
        var dismissal = Exam(ExamKind.Dismissal);
        dismissal.RecordResult(dismissal.Items[0].Id, ExamItemOutcome.Normal, null, null, Doctor, Now);
        var unfit = Exam();
        unfit.RecordResult(unfit.Items[0].Id, ExamItemOutcome.Altered, null, null, Doctor, Now);

        Assert.True(dismissal.Complete(Aptitude.Fit, null, null, null, null, Doctor, Now).IsSuccess);
        Assert.True(unfit.Complete(Aptitude.Unfit, null, null, null, Days(30), Doctor, Now).IsSuccess);
        Assert.Null(unfit.ValidUntil);
    }

    [Fact]
    public void Resultado_rejeita_pendente_e_data_futura()
    {
        var exam = Exam();
        var item = exam.Items[0].Id;

        Assert.Equal(OccupationalExamErrors.OutcomeInvalid, exam.RecordResult(item, ExamItemOutcome.Pending, null, null, Doctor, Now).Error);
        Assert.Equal(OccupationalExamErrors.PerformedInFuture, exam.RecordResult(item, ExamItemOutcome.Normal, null, Now.AddDays(1), Doctor, Now).Error);
        Assert.Equal(OccupationalExamErrors.ItemNotFound, exam.RecordResult(Guid.CreateVersion7(), ExamItemOutcome.Normal, null, null, Doctor, Now).Error);
    }

    [Fact]
    public void Itens_so_saem_sem_resultado_e_fica_sempre_um()
    {
        var audiometry = Type("Audiometria");
        var exam = Exam(ExamKind.Periodic, audiometry);

        Assert.Equal(OccupationalExamErrors.ItemDuplicated, exam.AddItem(audiometry, Now).Error);
        Assert.Equal(OccupationalExamErrors.ItemsRequired, exam.RemoveItem(exam.Items[0].Id, Now).Error);

        Assert.True(exam.AddItem(Type("ECG"), Now.AddMinutes(1)).IsSuccess);
        exam.RecordResult(exam.Items[0].Id, ExamItemOutcome.Normal, null, null, Doctor, Now);
        Assert.Equal(OccupationalExamErrors.ItemHasResult, exam.RemoveItem(exam.Items[0].Id, Now).Error);
        Assert.True(exam.RemoveItem(exam.Items[1].Id, Now).IsSuccess);
        Assert.Equal(Now, exam.ActivityAt);
    }

    [Fact]
    public void Cancelado_ou_concluido_nao_muda()
    {
        var exam = Exam();

        Assert.Equal(OccupationalExamErrors.CancellationReasonRequired, exam.Cancel("  ", Now).Error);
        Assert.True(exam.Cancel("Trabalhador faltou", Now).IsSuccess);
        Assert.Equal(OccupationalExamErrors.Closed, exam.Schedule(Now.AddDays(1), Now).Error);
        Assert.Equal(OccupationalExamErrors.Closed, exam.AddItem(Type("ECG"), Now).Error);
    }

    [Fact]
    public void Catalogo_valida_nome_e_estado()
    {
        Assert.Equal(ExamTypeErrors.NameInvalid, ExamType.Create(Guid.CreateVersion7(), Tenant, " ", ExamTypeCategory.Laboratory).Error);
        var type = Type("Hemograma");

        Assert.True(type.Deactivate().IsSuccess);
        Assert.Equal(ExamTypeErrors.AlreadyInactive, type.Deactivate().Error);
        Assert.True(type.Activate().IsSuccess);
        Assert.True(type.Update("Hemograma completo", ExamTypeCategory.Laboratory).IsSuccess);
        Assert.Equal(15, ExamType.Defaults.Count);
    }
}
