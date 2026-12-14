namespace Previta.Infrastructure.Persistence.Sql;

/// <summary>
/// ADR-022: papéis ADMIN, MANAGER e USER, sem papéis de plataforma, e trabalhadores com RLS.
/// </summary>
internal static class AdminManagerWorkersSql
{
    /// <summary>
    /// Converte as memberships existentes para os papéis novos (um único papel cada). Nas duas expressões
    /// <c>roles</c> e <c>company_scope</c> são os valores antigos (semântica do UPDATE).
    /// </summary>
    public const string MapRolesUp = """
        UPDATE identity.memberships
        SET roles = CASE
                WHEN 'TENANT_ADMIN' = ANY (roles) THEN ARRAY['ADMIN']
                WHEN 'COMPANY_ADMIN' = ANY (roles) AND cardinality(company_scope) > 0 THEN ARRAY['MANAGER']
                ELSE ARRAY['USER']
            END,
            company_scope = CASE WHEN 'TENANT_ADMIN' = ANY (roles) THEN '{}'::uuid[] ELSE company_scope END;
        """;

    /// <summary>Aproximação inversa (a anterior tinha mais papéis do que é possível recuperar).</summary>
    public const string MapRolesDown = """
        UPDATE identity.memberships
        SET roles = CASE
                WHEN 'ADMIN' = ANY (roles) THEN ARRAY['TENANT_ADMIN']
                WHEN 'MANAGER' = ANY (roles) THEN ARRAY['COMPANY_ADMIN']
                ELSE ARRAY['EMPLOYEE']
            END;
        """;

    public const string WorkersSecurityUp = """
        GRANT SELECT, INSERT, UPDATE ON org.workers TO previta_app;

        ALTER TABLE org.workers ENABLE ROW LEVEL SECURITY;
        ALTER TABLE org.workers FORCE ROW LEVEL SECURITY;
        CREATE POLICY tenant_isolation ON org.workers
            USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
            WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
        """;

    public const string WorkersSecurityDown = """
        DROP POLICY IF EXISTS tenant_isolation ON org.workers;
        ALTER TABLE org.workers NO FORCE ROW LEVEL SECURITY;
        ALTER TABLE org.workers DISABLE ROW LEVEL SECURITY;
        REVOKE ALL ON org.workers FROM previta_app;
        """;
}
