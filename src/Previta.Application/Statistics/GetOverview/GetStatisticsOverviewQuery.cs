using Previta.Application.Abstractions.Messaging;

namespace Previta.Application.Statistics.GetOverview;

/// <summary>Estatísticas da organização activa para o painel.</summary>
public sealed record GetStatisticsOverviewQuery : IQuery<StatisticsOverviewDto>;
