using System.ComponentModel;
using Microsoft.AspNetCore.Mvc;
using Previta.Api.Http;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Organization.Companies;
using Previta.Application.Organization.Companies.ActivateCompany;
using Previta.Application.Organization.Companies.CreateCompany;
using Previta.Application.Organization.Companies.DeactivateCompany;
using Previta.Application.Organization.Companies.GetCompany;
using Previta.Application.Organization.Companies.GetCompanyLogo;
using Previta.Application.Organization.Companies.GetCompanySubscription;
using Previta.Application.Organization.Companies.ListCompanies;
using Previta.Application.Organization.Companies.RenameCompany;
using Previta.Application.Organization.Companies.SetWorkerLimit;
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
        group.MapPatch("/{id:guid}", RenameAsync)
            .WithSummary("Muda o nome de uma empresa. Envie If-Match com o ETag para evitar sobrescrever alterações de outros.")
            .Produces<CompanyDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed);

        group.MapPut("/{id:guid}/worker-limit", SetWorkerLimitAsync)
            .WithSummary("Define o máximo de trabalhadores activos da empresa (null = sem limite). Só administradores. Aceita If-Match.")
            .Produces<CompanyDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapPost("/{id:guid}/deactivate", DeactivateAsync)
            .WithSummary("Desactiva uma empresa (deixa de aceitar operações novas; o histórico mantém-se).")
            .Produces<CompanyDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed);

        group.MapPost("/{id:guid}/activate", ActivateAsync)
            .WithSummary("Reactiva uma empresa desactivada.")
            .Produces<CompanyDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed);

        return group;
    }

    private static async Task<IResult> ListAsync(
        [AsParameters] ListParameters list,
        [Description("Filtra por estado: Active ou Inactive.")] string? status,
        ISender sender,
        CancellationToken ct) =>
        (await sender.SendAsync(new ListCompaniesQuery(list.Page, list.PageSize, list.Sort, list.Q, status), ct)).ToHttp(Results.Ok);

    private static async Task<IResult> CreateAsync([FromForm] CreateCompanyForm form, ISender sender, CancellationToken ct)
    {
        var logo = await FormFiles.ReadAsync(form.Logo, CompanyLogo.MaxBytes, ct);
        var command = new CreateCompanyCommand(form.Name, form.TaxNumber, form.Email, form.Phone, form.Address, form.ContactName, form.EmployeeLimit, logo);
        return (await sender.SendAsync(command, ct)).ToHttp(c => Results.Created($"/api/v1/companies/{c.Id}", c));
    }

    private static async Task<IResult> GetAsync(Guid id, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new GetCompanyQuery(id), ct)).ToHttp(c => EntityTags.OkWithTag(http, c, c.Version));

    private static async Task<IResult> GetLogoAsync(Guid id, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new GetCompanyLogoQuery(id), ct)).ToHttp(logo =>
        {
            http.Response.Headers.CacheControl = "private, max-age=300";
            return Results.File(logo.Content, logo.ContentType);
        });

    private static async Task<IResult> GetSubscriptionAsync(Guid id, ISender sender, CancellationToken ct) =>
        (await sender.SendAsync(new GetCompanySubscriptionQuery(id), ct)).ToHttp(Results.Ok);

    private static async Task<IResult> RenameAsync(Guid id, RenameRequest request, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new RenameCompanyCommand(id, request.Name, EntityTags.ExpectedVersion(http.Request)), ct))
            .ToHttp(c => EntityTags.OkWithTag(http, c, c.Version));

    private static async Task<IResult> SetWorkerLimitAsync(Guid id, WorkerLimitRequest request, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new SetWorkerLimitCommand(id, request.MaxWorkers, EntityTags.ExpectedVersion(http.Request)), ct))
            .ToHttp(c => EntityTags.OkWithTag(http, c, c.Version));

    private static async Task<IResult> DeactivateAsync(Guid id, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new DeactivateCompanyCommand(id, EntityTags.ExpectedVersion(http.Request)), ct))
            .ToHttp(c => EntityTags.OkWithTag(http, c, c.Version));

    private static async Task<IResult> ActivateAsync(Guid id, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new ActivateCompanyCommand(id, EntityTags.ExpectedVersion(http.Request)), ct))
            .ToHttp(c => EntityTags.OkWithTag(http, c, c.Version));
}

internal sealed record WorkerLimitRequest(int? MaxWorkers);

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
