using System.ComponentModel;
using Previta.Api.Http;
using Previta.Application.Common;
using Previta.Application.Platform.Billing;

namespace Previta.Api.Endpoints.Platform;

/// <summary>Tabela de preços, adesões das empresas e limite de colaboradores. Só equipa PREVITA.</summary>
internal static class BillingEndpoints
{
    public static RouteGroupBuilder MapBillingEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/platform").WithTags("Plataforma: cobrança").RequireAuthorization();

        group.MapPost("/billing/prices", SetPriceAsync)
            .WithSummary("Define uma nova versão da tabela de preços: adesão anual (ex.: 200000) e valor anual por colaborador. Adesões já emitidas não mudam.")
            .Produces<BillingPriceDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapGet("/billing/prices/current", GetCurrentPriceAsync)
            .WithSummary("Tabela de preços em vigor.")
            .Produces<BillingPriceDto>()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapGet("/billing/prices", ListPricesAsync)
            .WithSummary("Histórico da tabela de preços. Ordenação: effectiveFrom, createdAt (por omissão -effectiveFrom).")
            .Produces<PagedResult<BillingPriceDto>>();

        group.MapGet("/billing/subscriptions", ListSubscriptionsAsync)
            .WithSummary("Adesões de todas as empresas. Ordenação: periodEnd, periodStart, createdAt (por omissão -createdAt).")
            .Produces<PagedResult<SubscriptionDto>>();

        group.MapGet("/companies/{companyId:guid}/subscription", GetSubscriptionAsync)
            .WithSummary("Adesão activa de uma empresa, com cobranças.")
            .Produces<SubscriptionDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/companies/{companyId:guid}/employee-limit", IncreaseEmployeeLimitAsync)
            .WithSummary("Aumenta o limite de colaboradores de uma empresa (só aumenta). Emite a cobrança dos colaboradores acrescentados e fica auditado com o motivo.")
            .Produces<SubscriptionDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        return group;
    }

    private static async Task<IResult> SetPriceAsync(SetBillingPriceRequest request, BillingHandlers handler, CancellationToken ct) =>
        (await handler.SetPriceAsync(new SetBillingPriceCommand(request.AnnualAdhesionFee, request.PricePerEmployee, request.EffectiveFrom, request.Notes), ct))
            .ToHttp(p => Results.Created("/api/v1/platform/billing/prices/current", p));

    private static async Task<IResult> GetCurrentPriceAsync(BillingHandlers handler, CancellationToken ct) =>
        (await handler.GetCurrentPriceAsync(ct)).ToHttp(Results.Ok);

    private static async Task<IResult> ListPricesAsync([AsParameters] ListParameters list, BillingHandlers handler, CancellationToken ct) =>
        (await handler.ListPricesAsync(list.Page, list.PageSize, list.Sort, ct)).ToHttp(Results.Ok);

    private static async Task<IResult> ListSubscriptionsAsync(
        [AsParameters] ListParameters list,
        [Description("Filtra por tenant.")] Guid? tenantId,
        [Description("Filtra por empresa.")] Guid? companyId,
        [Description("Filtra por estado: Active, Expired ou Cancelled.")] string? status,
        [Description("true = só com cobranças por pagar; false = sem cobranças por pagar.")] bool? hasOutstanding,
        BillingHandlers handler,
        CancellationToken ct) =>
        (await handler.ListSubscriptionsAsync(list.Page, list.PageSize, list.Sort, tenantId, companyId, status, hasOutstanding, ct)).ToHttp(Results.Ok);

    private static async Task<IResult> GetSubscriptionAsync(Guid companyId, BillingHandlers handler, CancellationToken ct) =>
        (await handler.GetSubscriptionAsync(companyId, ct)).ToHttp(Results.Ok);

    private static async Task<IResult> IncreaseEmployeeLimitAsync(Guid companyId, IncreaseEmployeeLimitRequest request, BillingHandlers handler, CancellationToken ct) =>
        (await handler.IncreaseEmployeeLimitAsync(companyId, new IncreaseEmployeeLimitCommand(request.NewLimit, request.Reason), ct)).ToHttp(Results.Ok);
}

internal sealed record SetBillingPriceRequest(decimal? AnnualAdhesionFee, decimal? PricePerEmployee, DateTimeOffset? EffectiveFrom, string? Notes);

internal sealed record IncreaseEmployeeLimitRequest(int? NewLimit, string? Reason);
