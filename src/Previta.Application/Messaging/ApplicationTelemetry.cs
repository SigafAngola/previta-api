using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Previta.Application.Messaging;

/// <summary>
/// Nome da fonte de traces e do meter dos casos de uso, para o host os registar no OpenTelemetry.
/// Métrica: <c>previta.use_case.duration</c> (segundos) com as etiquetas <c>use_case</c> e <c>outcome</c>.
/// </summary>
public static class ApplicationTelemetry
{
    public const string Name = "Previta.Application";

    internal static readonly ActivitySource ActivitySource = new(Name);

    internal static readonly Meter Meter = new(Name);

    internal static readonly Histogram<double> UseCaseDuration = Meter.CreateHistogram<double>(
        "previta.use_case.duration",
        unit: "s",
        description: "Duração dos casos de uso, por caso de uso e resultado.");
}
