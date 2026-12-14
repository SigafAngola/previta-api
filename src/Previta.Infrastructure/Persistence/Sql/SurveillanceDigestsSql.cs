namespace Previta.Infrastructure.Persistence.Sql;

/// <summary>Registo dos resumos semanais enviados, com RLS por tenant. A aplicação (e o worker) lê e insere.</summary>
internal static class SurveillanceDigestsSql
{
    private const string Policy = "tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid";

    public const string Up = $"""
        GRANT SELECT, INSERT ON clinical.surveillance_digests TO previta_app;
        ALTER TABLE clinical.surveillance_digests ENABLE ROW LEVEL SECURITY;
        ALTER TABLE clinical.surveillance_digests FORCE ROW LEVEL SECURITY;
        CREATE POLICY tenant_isolation ON clinical.surveillance_digests USING ({Policy}) WITH CHECK ({Policy});
        """;

    public const string Down = """
        DROP POLICY IF EXISTS tenant_isolation ON clinical.surveillance_digests;
        REVOKE ALL ON clinical.surveillance_digests FROM previta_app;
        """;
}
