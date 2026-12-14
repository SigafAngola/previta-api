namespace Previta.Api.Endpoints;

/// <summary>Corpo comum aos PATCH que só mudam o nome (tenant, empresa).</summary>
internal sealed record RenameRequest(string? Name);
