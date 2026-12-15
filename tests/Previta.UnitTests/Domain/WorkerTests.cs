using Previta.Domain.Organization.Workers;

namespace Previta.UnitTests.Domain;

public sealed class WorkerTests
{
    private static readonly DateOnly Today = new(2026, 12, 14);

    private static WorkerProfile Valid(
        string? document = "bi-123",
        Gender? gender = Gender.Female,
        DateOnly? birthDate = null,
        string? address = " Rua Rainha Ginga, Luanda ",
        string? phone = null,
        string? email = null,
        string? employeeNumber = null) =>
        new(" Maria João ", document, null, gender, birthDate ?? new DateOnly(1990, 5, 17), address, phone, email, employeeNumber);

    [Fact]
    public void Guarda_os_dados_pessoais_normalizados()
    {
        var worker = Worker.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Valid(phone: "+244 923 000 000", email: " Maria@Empresa.AO ", employeeNumber: " kw-0001 "), Today).Value;

        Assert.Equal("Maria João", worker.FullName);
        Assert.Equal("BI-123", worker.DocumentNumber);
        Assert.Equal(Gender.Female, worker.Gender);
        Assert.Equal("Rua Rainha Ginga, Luanda", worker.Address);
        Assert.Equal("maria@empresa.ao", worker.Email);
        Assert.Equal("KW-0001", worker.EmployeeNumber);
        Assert.Null(worker.JobTitle);
    }

    [Fact]
    public void Obrigatorios_BI_genero_nascimento_e_morada()
    {
        Assert.Equal(WorkerErrors.DocumentNumberInvalid, Worker.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Valid(document: " "), Today).Error);
        Assert.Equal(WorkerErrors.GenderInvalid, Worker.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Valid(gender: null), Today).Error);
        Assert.Equal(WorkerErrors.AddressInvalid, Worker.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Valid(address: ""), Today).Error);
        var noBirth = new WorkerProfile(" Maria João ", "bi-123", null, Gender.Female, null, " Rua Rainha Ginga, Luanda ");
        Assert.Equal(WorkerErrors.BirthDateInvalid, Worker.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), noBirth, Today).Error);
    }

    [Theory]
    [InlineData("2012-12-14", true)]   // 14 anos feitos hoje
    [InlineData("2012-12-15", false)]  // faz 14 amanhã
    [InlineData("1926-12-14", true)]   // 100 anos
    [InlineData("1925-12-13", false)]  // mais de 100
    [InlineData("2030-01-01", false)]  // no futuro
    public void Idade_entre_14_e_100_anos(string birthDate, bool accepted)
    {
        var result = Worker.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Valid(birthDate: DateOnly.Parse(birthDate, System.Globalization.CultureInfo.InvariantCulture)), Today);

        Assert.Equal(accepted, result.IsSuccess);
    }

    [Theory]
    [InlineData("liga-me", null)]
    [InlineData(null, "sem-arroba")]
    [InlineData(null, "a@b")]
    [InlineData(null, "a b@c.ao")]
    public void Recusa_telefone_e_email_invalidos(string? phone, string? email)
    {
        var result = Worker.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Valid(phone: phone, email: email), Today);

        Assert.True(result.IsFailure);
    }
}
