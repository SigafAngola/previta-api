using Previta.Domain.Organization.Companies;
using Previta.Domain.Platform.Billing;

namespace Previta.UnitTests.Domain;

public sealed class BillingTests
{
    private static readonly DateOnly Start = new(2026, 12, 13);

    private static BillingPrice Price(decimal adhesion = 200_000m, decimal perEmployee = 1_500m) =>
        BillingPrice.Create(Guid.CreateVersion7(), adhesion, perEmployee, DateTimeOffset.UnixEpoch, null).Value;

    private static Subscription Start50() =>
        Subscription.Start(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Price(), 50, Start).Value;

    [Fact]
    public void Adesao_anual_soma_adesao_e_colaboradores_contratados()
    {
        var s = Start50();

        Assert.Equal(200_000m + (50 * 1_500m), s.TotalAmount);
        Assert.Equal(s.TotalAmount, s.OutstandingAmount);
        Assert.Equal(new DateOnly(2027, 12, 12), s.PeriodEnd);
        Assert.Equal([ChargeKind.Adhesion, ChargeKind.Employees], s.Charges.Select(c => c.Kind));
        Assert.All(s.Charges, c => Assert.Equal(ChargeStatus.Unpaid, c.Status));
    }

    [Fact]
    public void Acrescimo_anual_entra_no_pacote_e_cobra_os_meses_que_faltam()
    {
        var s = Start50();

        // 13/03/2027 até 12/12/2027: 9 meses (o mês começado conta inteiro).
        var charge = s.AddEmployees(30, ExtensionPeriod.Annual, 1, Start.AddMonths(3)).Value;

        Assert.Equal(9, charge.Periods);
        Assert.Equal(s.PeriodEnd, charge.ValidUntil);
        Assert.Equal(1_125m, charge.UnitPrice);
        Assert.Equal(33_750m, charge.Amount);
        Assert.Equal(50, s.EmployeeLimit);
        Assert.Equal(80, s.EffectiveEmployeeLimit(Start.AddMonths(3)));
        Assert.Equal(50, s.EffectiveEmployeeLimit(Start.AddMonths(2)));
    }

    [Fact]
    public void Acrescimo_mensal_cobra_N_doze_avos_e_expira()
    {
        var s = Start50();
        var on = Start.AddDays(10);

        var charge = s.AddEmployees(10, ExtensionPeriod.Monthly, 2, on).Value;

        Assert.Equal(250m, charge.UnitPrice);
        Assert.Equal(2_500m, charge.Amount);
        Assert.Equal(on.AddMonths(2).AddDays(-1), charge.ValidUntil);
        Assert.Equal(60, s.EffectiveEmployeeLimit(charge.ValidUntil!.Value));
        Assert.Equal(50, s.EffectiveEmployeeLimit(charge.ValidUntil!.Value.AddDays(1)));
    }

    [Fact]
    public void Acrescimo_semanal_cobra_N_cinquenta_e_dois_avos()
    {
        var s = Start50();

        var charge = s.AddEmployees(4, ExtensionPeriod.Weekly, 3, Start).Value;

        Assert.Equal(86.54m, charge.UnitPrice);
        Assert.Equal(346.16m, charge.Amount);
        Assert.Equal(Start.AddDays(20), charge.ValidUntil);
    }

    [Fact]
    public void Acrescimo_nao_passa_do_fim_da_adesao()
    {
        var s = Start50();

        Assert.Equal(BillingErrors.ExtensionBeyondPeriod, s.AddEmployees(5, ExtensionPeriod.Monthly, 3, s.PeriodEnd.AddMonths(-1)).Error);
        Assert.Equal(BillingErrors.ExtensionPeriodsInvalid, s.AddEmployees(5, ExtensionPeriod.Monthly, 13, Start).Error);
        Assert.Equal(BillingErrors.ExtensionPeriodsInvalid, s.AddEmployees(5, ExtensionPeriod.Weekly, 0, Start).Error);
        Assert.Equal(2, s.Charges.Count);
    }

    [Fact]
    public void Preco_por_empresa_recalcula_colaboradores_por_pagar()
    {
        var s = Start50();

        Assert.True(s.SetPricePerEmployee(2_000m).IsSuccess);

        Assert.Equal(2_000m, s.PricePerEmployee);
        Assert.Equal(200_000m + (50 * 2_000m), s.TotalAmount);
        Assert.Equal(1_000m, s.AddEmployees(1, ExtensionPeriod.Monthly, 6, Start).Value.UnitPrice);
        Assert.Equal(BillingErrors.PricePerEmployeeInvalid, s.SetPricePerEmployee(-5m).Error);
    }

    [Fact]
    public void Capacidade_respeita_o_limite_em_vigor()
    {
        var s = Start50();
        s.AddEmployees(5, ExtensionPeriod.Weekly, 1, Start);

        Assert.True(s.EnsureEmployeeCapacity(54, Start).IsSuccess);
        Assert.Equal(BillingErrors.EmployeeLimitReached, s.EnsureEmployeeCapacity(55, Start).Error);
        Assert.Equal(BillingErrors.EmployeeLimitReached, s.EnsureEmployeeCapacity(50, Start.AddDays(7)).Error);
        Assert.True(s.EnsureEmployeeCapacity(40, Start.AddDays(7), 10).IsSuccess);
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(-1, 100)]
    [InlineData(200_000.001, 100)]
    public void Adesao_tem_de_ser_positiva_com_2_casas(double adhesion, double perEmployee)
    {
        var result = BillingPrice.Create(Guid.CreateVersion7(), (decimal)adhesion, (decimal)perEmployee, DateTimeOffset.UnixEpoch, null);

        Assert.Equal(BillingErrors.AdhesionFeeInvalid, result.Error);
    }

    [Fact]
    public void Valor_por_colaborador_pode_ser_zero_mas_nao_negativo()
    {
        Assert.True(BillingPrice.Create(Guid.CreateVersion7(), 200_000m, 0m, DateTimeOffset.UnixEpoch, null).IsSuccess);
        Assert.Equal(BillingErrors.PricePerEmployeeInvalid, BillingPrice.Create(Guid.CreateVersion7(), 200_000m, -1m, DateTimeOffset.UnixEpoch, null).Error);
    }

    [Fact]
    public void Limite_inicial_tem_de_ser_pelo_menos_1()
    {
        var result = Subscription.Start(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Price(), 0, Start);

        Assert.Equal(BillingErrors.EmployeeLimitInvalid, result.Error);
    }

    [Fact]
    public void Logotipo_aceita_PNG_JPEG_e_WebP_pela_assinatura()
    {
        var company = Company.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), "Empresa", "5417000001").Value;

        Assert.Equal("image/png", CompanyLogo.Create(company, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0]).Value.ContentType);
        Assert.Equal("image/jpeg", CompanyLogo.Create(company, [0xFF, 0xD8, 0xFF, 0xE0]).Value.ContentType);
        Assert.Equal("image/webp", CompanyLogo.Create(company, "RIFF\0\0\0\0WEBPVP8 "u8.ToArray()).Value.ContentType);
        Assert.Equal(CompanyErrors.LogoInvalid, CompanyLogo.Create(company, "<svg></svg>"u8.ToArray()).Error);
        Assert.Equal(CompanyErrors.LogoRequired, CompanyLogo.Create(company, []).Error);
        Assert.True(company.HasLogo);
    }

    [Fact]
    public void Logotipo_trocado_segue_as_mesmas_regras()
    {
        var company = Company.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), "Empresa", "5417000001").Value;
        var logo = CompanyLogo.Create(company, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0]).Value;

        Assert.True(logo.Replace([0xFF, 0xD8, 0xFF, 0xE0]).IsSuccess);
        Assert.Equal("image/jpeg", logo.ContentType);
        Assert.Equal(CompanyErrors.LogoInvalid, logo.Replace("<svg></svg>"u8.ToArray()).Error);
        Assert.Equal("image/jpeg", logo.ContentType);
    }

    [Theory]
    [InlineData("nao-e-email", "+244 923 000 000", "ORG.COMPANY.EMAIL_INVALID")]
    [InlineData("rh@empresa.ao", "", "ORG.COMPANY.PHONE_INVALID")]
    [InlineData("rh@empresa.ao", "923-abc", "ORG.COMPANY.PHONE_INVALID")]
    public void Registo_de_empresa_valida_contactos(string email, string phone, string code)
    {
        var result = Company.Register(Guid.CreateVersion7(), Guid.CreateVersion7(), new CompanyRegistration("Empresa", "5417000001", email, phone, null, null));

        Assert.Equal(code, result.Error!.Code);
    }
}
