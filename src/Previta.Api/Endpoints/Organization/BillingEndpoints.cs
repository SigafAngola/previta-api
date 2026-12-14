using Microsoft.AspNetCore.Mvc;
using Previta.Api.Http;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Billing;
using Previta.Application.Common;
using Previta.Application.Security;

namespace Previta.Api.Endpoints.Organization;

internal static class BillingEndpoints
{
    private const long MaximumProofLength = 10 * 1024 * 1024;

    public static RouteGroupBuilder MapBillingEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/billing").WithTags("Licenças").RequireAuthorization();

        group.MapPost("/companies/activate-all-without-proof", ActivateAllCompaniesWithoutProofAsync)
            .WithSummary("Activa, com excepção administrativa auditada, todas as empresas do tenant sem licença válida e sem comprovativo.")
            .Produces<BulkCompanyLicenseActivationResult>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);

        MapTarget(group.MapGroup("/organization/licenses"), LicenseHolder.Organization);
        MapTarget(group.MapGroup("/companies/{companyId:guid}/licenses"), LicenseHolder.Company);

        return group;
    }

    private static void MapTarget(RouteGroupBuilder group, LicenseHolder target)
    {
        group.MapGet("/", (Guid? companyId, [AsParameters] ListParameters list, string? status, ISender sender, ITenantContext context, CancellationToken ct) =>
                ListAsync(target, TargetId(target, companyId, context), list, status, sender, ct))
            .WithSummary("Lista o histórico paginado de comprovativos e licenças. Ordenação: submittedAt (por omissão -submittedAt), status, validFrom, validUntil, proofName. q pesquisa nome do comprovativo ou motivo de rejeição.")
            .Produces<PagedResult<LicenseDto>>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/", (Guid? companyId, [FromForm] IFormFile? proof, ISender sender, ITenantContext context, CancellationToken ct) =>
                SubmitAsync(target, TargetId(target, companyId, context), proof, sender, ct))
            .Accepts<IFormFile>("multipart/form-data")
            .DisableAntiforgery()
            .WithSummary("Submete um comprovativo de pagamento para revisão pelo administrador da organização.")
            .Produces<LicenseDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);

        if (target == LicenseHolder.Company)
        {
            group.MapPost("/activate-without-proof", ActivateWithoutProofAsync)
                .WithSummary("Activa a licença de uma empresa sem comprovativo, por excepção administrativa auditada. Exige motivo e validade.")
                .Produces<LicenseDto>(StatusCodes.Status201Created)
                .ProducesValidationProblem()
                .ProducesProblem(StatusCodes.Status403Forbidden)
                .ProducesProblem(StatusCodes.Status404NotFound)
                .ProducesProblem(StatusCodes.Status409Conflict);
        }

        group.MapGet("/{licenseId:guid}", (Guid licenseId, Guid? companyId, ISender sender, ITenantContext context, HttpContext http, CancellationToken ct) =>
                GetAsync(target, TargetId(target, companyId, context), licenseId, sender, http, ct))
            .WithSummary("Obtém o estado e validade de uma licença.")
            .Produces<LicenseDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/{licenseId:guid}/proof", (Guid licenseId, Guid? companyId, ISender sender, ITenantContext context, CancellationToken ct) =>
                DownloadProofAsync(target, TargetId(target, companyId, context), licenseId, sender, ct))
            .WithSummary("Descarrega o comprovativo de pagamento.")
            .Produces(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{licenseId:guid}/approve", (Guid licenseId, Guid? companyId, ApproveLicenseRequest request, ISender sender, ITenantContext context, HttpContext http, CancellationToken ct) =>
                ApproveAsync(target, TargetId(target, companyId, context), licenseId, request, sender, http, ct))
            .WithSummary("Aprova o comprovativo, define a validade e activa a organização ou empresa.")
            .Produces<LicenseDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed);

        group.MapPost("/{licenseId:guid}/reject", (Guid licenseId, Guid? companyId, RejectLicenseRequest request, ISender sender, ITenantContext context, HttpContext http, CancellationToken ct) =>
                RejectAsync(target, TargetId(target, companyId, context), licenseId, request, sender, http, ct))
            .WithSummary("Rejeita um comprovativo pendente, com motivo.")
            .Produces<LicenseDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed);
    }

    private static Guid TargetId(LicenseHolder target, Guid? companyId, ITenantContext context) =>
        target == LicenseHolder.Organization ? context.TenantId ?? Guid.Empty : companyId ?? Guid.Empty;

    private static async Task<IResult> ListAsync(
        LicenseHolder target,
        Guid targetId,
        ListParameters list,
        string? status,
        ISender sender,
        CancellationToken ct) =>
        (await sender.SendAsync(new ListLicensesQuery(target, targetId, list.Page, list.PageSize, list.Sort, list.Q, status), ct)).ToHttp(Results.Ok);

    private static async Task<IResult> ActivateWithoutProofAsync(
        Guid companyId,
        ActivateWithoutProofRequest request,
        ISender sender,
        CancellationToken ct) =>
        (await sender.SendAsync(
            new ActivateLicenseWithoutProofCommand(companyId, request.ValidFrom, request.ValidUntil, request.Reason),
            ct))
        .ToHttp(license => Results.Created(
            $"/api/v1/billing/companies/{companyId}/licenses/{license.Id}",
            license));

    private static async Task<IResult> ActivateAllCompaniesWithoutProofAsync(
        ActivateWithoutProofRequest request,
        ISender sender,
        CancellationToken ct) =>
        (await sender.SendAsync(
            new ActivateAllCompanyLicensesWithoutProofCommand(request.ValidFrom, request.ValidUntil, request.Reason),
            ct))
        .ToHttp(Results.Ok);

    private static async Task<IResult> SubmitAsync(
        LicenseHolder target,
        Guid targetId,
        IFormFile? proof,
        ISender sender,
        CancellationToken ct)
    {
        byte[]? contents = null;
        string? contentType = null;
        string? fileName = proof?.FileName;

        if (proof is { Length: > 0 and <= MaximumProofLength })
        {
            await using var input = proof.OpenReadStream();
            contents = new byte[checked((int)proof.Length)];
            await input.ReadExactlyAsync(contents, ct);
            contentType = DetectContentType(contents);
        }

        var result = await sender.SendAsync(
            new SubmitLicenseProofCommand(target, targetId, fileName, contentType, contents),
            ct);
        return result.ToHttp(license =>
        {
            var location = $"/api/v1/billing/{(target == LicenseHolder.Organization ? "organization" : $"companies/{targetId}")}/licenses/{license.Id}";
            return Results.Created(location, license);
        });
    }

    private static async Task<IResult> GetAsync(
        LicenseHolder target,
        Guid targetId,
        Guid licenseId,
        ISender sender,
        HttpContext http,
        CancellationToken ct) =>
        (await sender.SendAsync(new GetLicenseQuery(licenseId, target, targetId), ct))
        .ToHttp(license => EntityTags.OkWithTag(http, license, license.Version));

    private static async Task<IResult> DownloadProofAsync(
        LicenseHolder target,
        Guid targetId,
        Guid licenseId,
        ISender sender,
        CancellationToken ct) =>
        (await sender.SendAsync(new GetLicenseProofQuery(licenseId, target, targetId), ct))
        .ToHttp(download => Results.File(download.Contents, download.ContentType, download.FileName));

    private static async Task<IResult> ApproveAsync(
        LicenseHolder target,
        Guid targetId,
        Guid licenseId,
        ApproveLicenseRequest request,
        ISender sender,
        HttpContext http,
        CancellationToken ct) =>
        (await sender.SendAsync(new ApproveLicenseCommand(
            licenseId,
            target,
            targetId,
            request.ValidFrom,
            request.ValidUntil,
            EntityTags.ExpectedVersion(http.Request)), ct))
        .ToHttp(license => EntityTags.OkWithTag(http, license, license.Version));

    private static async Task<IResult> RejectAsync(
        LicenseHolder target,
        Guid targetId,
        Guid licenseId,
        RejectLicenseRequest request,
        ISender sender,
        HttpContext http,
        CancellationToken ct) =>
        (await sender.SendAsync(new RejectLicenseCommand(
            licenseId,
            target,
            targetId,
            request.Reason,
            EntityTags.ExpectedVersion(http.Request)), ct))
        .ToHttp(license => EntityTags.OkWithTag(http, license, license.Version));

    private static string? DetectContentType(ReadOnlySpan<byte> contents)
    {
        if (contents.StartsWith("%PDF-"u8))
        {
            return "application/pdf";
        }

        if (contents.Length >= 8
            && contents[0] == 0x89
            && contents[1] == 0x50
            && contents[2] == 0x4E
            && contents[3] == 0x47
            && contents[4] == 0x0D
            && contents[5] == 0x0A
            && contents[6] == 0x1A
            && contents[7] == 0x0A)
        {
            return "image/png";
        }

        if (contents.Length >= 3 && contents[0] == 0xFF && contents[1] == 0xD8 && contents[2] == 0xFF)
        {
            return "image/jpeg";
        }

        return null;
    }
}

internal sealed record ActivateWithoutProofRequest(DateOnly ValidFrom, DateOnly ValidUntil, string? Reason);

internal sealed record ApproveLicenseRequest(DateOnly ValidFrom, DateOnly ValidUntil);

internal sealed record RejectLicenseRequest(string? Reason);
