using Previta.Application.Abstractions.Messaging;

namespace Previta.Application.Organization.Workers.GetWorker;

/// <summary>Obter um trabalhador do tenant activo, dentro do âmbito de empresas da membership.</summary>
public sealed record GetWorkerQuery(Guid WorkerId) : IQuery<WorkerDto>;
