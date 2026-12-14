namespace Previta.Application.Abstractions.Messaging;

/// <summary>Ausência de valor, para comandos que só indicam sucesso ou erro.</summary>
public readonly record struct Unit
{
    public static readonly Unit Value;
}
