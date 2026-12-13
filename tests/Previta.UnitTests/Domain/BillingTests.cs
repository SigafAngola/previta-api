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
    public void Aumentar_limite_cobra_so_os_colaboradores_acrescentados()
    {
        var s = Start50();

        var charge = s.IncreaseEmployeeLimit(80, Start.AddMonths(3));

        Assert.True(charge.IsSuccess);
        Assert.Equal(30, charge.Value.Quantity);
        Assert.Equal(45_000m, charge.Value.Amount);
        Assert.Equal(80, s.EmployeeLimit);
        Assert.Equal(200_000m + (80 * 1_500m), s.TotalAmount);
    }

    [Theory]
    [InlineData(50)]
    [InlineData(10)]
    public void Limite_nao_diminui_nem_fica_igual(int newLimit)
    {
        var s = Start50();

        var result = s.IncreaseEmployeeLimit(newLimit, Start);

        Assert.Equal(BillingErrors.EmployeeLimitNotIncreased, result.Error);
        Assert.Equal(50, s.EmployeeLimit);
        Assert.Equal(2, s.Charges.Count);
    }

    [Fact]
    public void Capacidade_respeita_o_limite_contratado()
    {
        var s = Start50();

        Assert.True(s.EnsureEmployeeCapacity(49).IsSuccess);
        Assert.True(s.EnsureEmployeeCapacity(40, 10).IsSuccess);
        Assert.Equal(BillingErrors.EmployeeLimitReached, s.EnsureEmployeeCapacity(50).Error);
        Assert.Equal(BillingErrors.EmployeeLimitReached, s.EnsureEmployeeCapacity(45, 6).Error);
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
