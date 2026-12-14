using Previta.Domain.Clinical.Staff;
using Previta.Domain.Identity;

namespace Previta.UnitTests.Domain;

public sealed class ClinicalProfessionalTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Cedula_fica_em_maiusculas_e_os_opcionais_vazios_ficam_nulos()
    {
        var professional = ClinicalProfessional.Create(Guid.NewGuid(), Guid.NewGuid(), " oma-2041 ", "  ", "", Now).Value;

        Assert.Equal("OMA-2041", professional.LicenseNumber);
        Assert.Null(professional.Specialty);
        Assert.Null(professional.Phone);
    }

    [Theory]
    [InlineData(" ", null, "CLINICAL.STAFF.LICENSE_INVALID")]
    [InlineData("OMA-1", "liga-me", "CLINICAL.STAFF.PHONE_INVALID")]
    [InlineData("OMA-1", "+244 923 000 000 000 000 000 000", "CLINICAL.STAFF.PHONE_INVALID")]
    public void Recusa_dados_invalidos(string license, string? phone, string code)
    {
        var result = ClinicalProfessional.Create(Guid.NewGuid(), Guid.NewGuid(), license, null, phone, Now);

        Assert.True(result.IsFailure);
        Assert.Equal(code, result.Error.Code);
    }

    [Fact]
    public void Papel_principal_e_o_de_medico_quando_ha_varios()
    {
        Assert.Equal(Roles.OccupationalDoctor, ClinicalProfessional.ClinicalRoleOf([Roles.Nurse, Roles.OccupationalDoctor]));
        Assert.Equal(Roles.LaboratoryTechnician, ClinicalProfessional.ClinicalRoleOf([Roles.LaboratoryTechnician]));
        Assert.Null(ClinicalProfessional.ClinicalRoleOf([Roles.HrManager]));
    }
}
