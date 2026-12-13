using System.ComponentModel;
using Microsoft.AspNetCore.Mvc;

namespace Previta.Api.Endpoints;

/// <summary>
/// Parâmetros comuns de listagem, iguais em todos os endpoints (ADR-016).
/// </summary>
internal sealed record ListParameters(
    [FromQuery(Name = "page")][property: Description("Página, a partir de 1. Por omissão 1.")] int? Page,
    [FromQuery(Name = "pageSize")][property: Description("Itens por página, de 1 a 100. Por omissão 20.")] int? PageSize,
    [FromQuery(Name = "sort")][property: Description("Campo de ordenação; prefixo '-' para descendente (ex.: -createdAt).")] string? Sort,
    [FromQuery(Name = "q")][property: Description("Pesquisa de texto (até 100 caracteres).")] string? Q);
