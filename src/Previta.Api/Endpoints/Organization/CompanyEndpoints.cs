using System.ComponentModel;
using Microsoft.AspNetCore.Mvc;
using Previta.Api.Http;
using Previta.Application.Common;
using Previta.Application.Organization.Companies;
using Previta.Application.Platform.Billing;
using Previta.Domain.Organization.Companies;

namespace Previta.Api.Endpoints.Organization;

internal static class CompanyEndpoints
{
    public static RouteGroupBuilder MapCompanyEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/companies").WithTags("Empresas").RequireAuthorization();

        group.MapGet("/", ListAsync)
            .WithSummary("Lista as empresas do tenant activo (limitadas ao âmbito da membership). Ordenação: name, taxNumber, createdAt. q pesquisa nome ou NIF.")
            .Produces<PagedResult<CompanyDto>>();

        // multipart/form-data por causa do logotipo. API sem cookies (JWT no header): antiforgery não se aplica.
        group.MapPost("/", CreateAsync)
            .WithSummary("Regista uma empresa cliente no tenant activo (multipart/form-data, com logotipo obrigatório). Emite a adesão anual: adesão + colaboradores contratados × valor por colaborador, com os preços em vigor. Envia o email de boas-vindas à empresa.")
            .Accepts<CreateCompanyForm>("multipart/form-data")
            .DisableAntiforgery()
            .Produces<CompanyDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapGet("/{id:guid}", GetAsync)
            .WithSummary("Obtém uma empresa do tenant activo.")
            .Produces<CompanyDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/{id:guid}/logo", GetLogoAsync)
            .WithSummary("Logotipo da empresa (PNG, JPEG ou WebP).")
            .Produces(StatusCodes.Status200OK, contentType: "image/png")
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/{id:guid}/subscription", GetSubscriptionAsync)
            .WithSummary("Adesão anual da empresa: limite de colaboradores, valores e cobranças. Só administradores do tenant.")
            .Produces<SubscriptionDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        return group;
    }

    private static async Task<IResult> ListAsync(
        [AsParameters] ListParameters list,
        [Description("Filtra por estado: Active ou Inactive.")] string? status,
        CompanyHandlers handler,
        CancellationToken ct) =>
        (await handler.ListAsync(list.Page, list.PageSize, list.Sort, list.Q, status, ct)).ToHttp(Results.Ok);

    private static async Task<IResult> CreateAsync([FromForm] CreateCompanyForm form, CompanyHandlers handler, CancellationToken ct)
    {
        var logo = await FormFiles.ReadAsync(form.Logo, CompanyLogo.MaxBytes, ct);
        var command = new CreateCompanyCommand(form.Name, form.TaxNumber, form.Email, form.Phone, form.Address, form.ContactName, form.EmployeeLimit, logo);
        return (await handler.CreateAsync(command, ct)).ToHttp(c => Results.Created($"/api/v1/companies/{c.Id}", c));
    }

    private static async Task<IResult> GetAsync(Guid id, CompanyHandlers handler, HttpContext http, CancellationToken ct) =>
        (await handler.GetAsync(id, ct)).ToHttp(c =>
        {
            http.Response.Headers.ETag = $"\"{c.Version}\"";
            return Results.Ok(c);
        });

    private static async Task<IResult> GetLogoAsync(Guid id, CompanyHandlers handler, HttpContext http, CancellationToken ct) =>
        (await handler.GetLogoAsync(id, ct)).ToHttp(logo =>
        {
            http.Response.Headers.CacheControl = "private, max-age=300";
            return Results.File(logo.Content, logo.ContentType);
        });

    private static async Task<IResult> GetSubscriptionAsync(Guid id, CompanyHandlers handler, CancellationToken ct) =>
        (await handler.GetSubscriptionAsync(id, ct)).ToHttp(Results.Ok);
}

/// <summary>Formulário de registo de empresa. Não tem TenantId: vem sempre do contexto autenticado.</summary>
internal sealed class CreateCompanyForm
{
    [Description("Nome da empresa.")]
    public string? Name { get; set; }

    [Description("NIF (5 a 20 letras ou dígitos).")]
    public string? TaxNumber { get; set; }

    [Description("Email de contacto: recebe o email de boas-vindas.")]
    public string? Email { get; set; }

    [Description("Telefone.")]
    public string? Phone { get; set; }

    [Description("Morada (opcional).")]
    public string? Address { get; set; }

    [Description("Pessoa responsável (opcional).")]
    public string? ContactName { get; set; }

    [Description("Número de colaboradores contratado (limite). Depois só a equipa PREVITA o aumenta.")]
    public int? EmployeeLimit { get; set; }

    [Description("Logotipo: PNG, JPEG ou WebP até 1 MB.")]
    public IFormFile? Logo { get; set; }
}

internal static class FormFiles
{
    /// <summary>
    /// Lê o ficheiro até <paramref name="maxBytes"/> + 1 bytes: um ficheiro maior devolve esse tamanho e é recusado
    /// na validação, sem carregar o resto em memória.
    /// </summary>
    public static async Task<byte[]?> ReadAsync(IFormFile? file, int maxBytes, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return null;
        }

        await using var stream = file.OpenReadStream();
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > maxBytes)
            {
                break;
            }
        }

        return buffer.ToArray();
    }
}
