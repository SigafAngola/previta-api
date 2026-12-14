namespace Previta.Application.Clinical.Staff;

/// <summary>
/// Um profissional do corpo clínico. <see cref="Role"/> é o papel clínico principal (OCCUPATIONAL_DOCTOR, NURSE ou
/// LABORATORY_TECHNICIAN); <see cref="Registered"/> diz se já tem cédula profissional registada.
/// <see cref="ExamsCompleted"/> conta os exames que concluiu (fichas de aptidão emitidas).
/// </summary>
public sealed record ClinicalStaffDto(
    Guid UserId,
    Guid MembershipId,
    string DisplayName,
    string Email,
    string Role,
    IReadOnlyList<string> Roles,
    string Status,
    string? LicenseNumber,
    string? Specialty,
    string? Phone,
    bool Registered,
    int ExamsCompleted,
    DateTimeOffset JoinedAt);
