using Previta.Application.Abstractions.Messaging;

namespace Previta.Application.Support.GetErrorReport;

/// <summary>Encontrar um erro da organização pela referência mostrada ao utilizador.</summary>
public sealed record GetErrorReportQuery(string? Reference) : IQuery<ErrorReportDto>;
