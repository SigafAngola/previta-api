using System.ComponentModel;
using Previta.Api.Http;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Clinical.Staff;
using Previta.Application.Clinical.Staff.GetClinicalProfessional;
using Previta.Application.Clinical.Staff.ListClinicalStaff;
using Previta.Application.Clinical.Staff.RegisterClinicalProfessional;
using Previta.Application.Clinical.Staff.UpdateClinicalProfessional;
using Previta.Application.Common;

namespace Previta.Api.Endpoints.Clinical;

/// <summary>Corpo clínico: médicos, enfermeiros e técnicos de laboratório da organização, com a cédula profissional.</summary>
internal static class ClinicalStaffEndpoints
{
    public static RouteGroupBuilder MapClinicalStaffEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/clinical/staff").WithTags("Medicina do trabalho").RequireAuthorization();

        group.MapGet("/", ListAsync)
            .WithSummary("Lista o corpo clínico. Ordenação: displayName (omissão), createdAt, examsCompleted. q pesquisa nome, email e cédula.")
            .Produces<PagedResult<ClinicalStaffDto>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapPost("/", RegisterAsync)
            .WithSummary("Regista um médico, enfermeiro ou técnico de laboratório: conta, papel clínico em toda a organização e cédula profissional.")
            .Produces<ClinicalStaffDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapGet("/{userId:guid}", GetAsync)
            .WithSummary("Um profissional do corpo clínico, pelo utilizador.")
            .Produces<ClinicalStaffDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPut("/{userId:guid}", UpdateAsync)
            .WithSummary("Regista ou corrige a cédula, a especialidade e o telefone de quem já tem papel clínico.")
            .Produces<ClinicalStaffDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return group;
    }

    private static async Task<IResult> ListAsync(
        [AsParameters] ListParameters list,
        [Description("OCCUPATIONAL_DOCTOR, NURSE ou LABORATORY_TECHNICIAN.")] string? role,
        [Description("Active (omissão) ou Revoked.")] string? status,
        [Description("true = com cédula registada; false = sem cédula.")] bool? registered,
        ISender sender,
        CancellationToken ct) =>
        (await sender.SendAsync(new ListClinicalStaffQuery(list.Page, list.PageSize, list.Sort, list.Q, role, status, registered), ct)).ToHttp(Results.Ok);

    private static async Task<IResult> RegisterAsync(RegisterClinicalProfessionalRequest request, ISender sender, CancellationToken ct) =>
        (await sender.SendAsync(
            new RegisterClinicalProfessionalCommand(request.Email, request.DisplayName, request.InitialPassword, request.Role, request.LicenseNumber, request.Specialty, request.Phone),
            ct)).ToHttp(p => Results.Created($"/api/v1/clinical/staff/{p.UserId}", p));

    private static async Task<IResult> GetAsync(Guid userId, ISender sender, CancellationToken ct) =>
        (await sender.SendAsync(new GetClinicalProfessionalQuery(userId), ct)).ToHttp(Results.Ok);

    private static async Task<IResult> UpdateAsync(Guid userId, ClinicalProfessionalRequest request, ISender sender, CancellationToken ct) =>
        (await sender.SendAsync(new UpdateClinicalProfessionalCommand(userId, request.LicenseNumber, request.Specialty, request.Phone), ct)).ToHttp(Results.Ok);
}

internal sealed record RegisterClinicalProfessionalRequest(
    string? Email,
    string? DisplayName,
    string? InitialPassword,
    string? Role,
    string? LicenseNumber,
    string? Specialty,
    string? Phone);

internal sealed record ClinicalProfessionalRequest(string? LicenseNumber, string? Specialty, string? Phone);
