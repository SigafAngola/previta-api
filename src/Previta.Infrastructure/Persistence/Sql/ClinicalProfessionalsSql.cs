namespace Previta.Infrastructure.Persistence.Sql;

/// <summary>Registo profissional do corpo clínico, com RLS por tenant. A aplicação lê, regista e corrige.</summary>
internal static class ClinicalProfessionalsSql
{
    private const string Policy = "tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid";

    public const string Up = $"""
        GRANT SELECT, INSERT, UPDATE ON clinical.clinical_professionals TO previta_app;
        ALTER TABLE clinical.clinical_professionals ENABLE ROW LEVEL SECURITY;
        ALTER TABLE clinical.clinical_professionals FORCE ROW LEVEL SECURITY;
        CREATE POLICY tenant_isolation ON clinical.clinical_professionals USING ({Policy}) WITH CHECK ({Policy});
        """;

    public const string Down = """
        DROP POLICY IF EXISTS tenant_isolation ON clinical.clinical_professionals;
        REVOKE ALL ON clinical.clinical_professionals FROM previta_app;
        """;
}
