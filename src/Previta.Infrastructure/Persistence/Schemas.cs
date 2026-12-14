namespace Previta.Infrastructure.Persistence;

/// <summary>
/// Um schema PostgreSQL por bounded context (arquitectura v0.1, secção 4.1).
/// O schema <c>clinical</c> terá DbContext e papel de base de dados próprios (ADR-005).
/// </summary>
public static class Schemas
{
    public const string Platform = "platform";
    public const string Identity = "identity";
    public const string Organization = "org";
    public const string Provider = "provider";
    public const string Clinical = "clinical";
    public const string Safety = "safety";
    public const string Compliance = "compliance";
    public const string Operations = "ops";
    public const string Billing = "billing";
    public const string Documents = "docs";
    public const string Audit = "audit";
    public const string Support = "support";
}
