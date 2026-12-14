namespace Previta.Infrastructure.Persistence.Sql;

/// <summary>
/// Papel de base de dados da aplicação, permissões mínimas e Row-Level Security (ADR-003).
/// <para>
/// <c>previta_app</c> é um papel de grupo sem login. Cada ambiente cria o seu utilizador de login
/// (ex.: <c>previta_api</c>, com password do cofre de segredos) e faz <c>GRANT previta_app TO previta_api</c>.
/// A API e o Worker ligam-se com esse utilizador; só o migrator usa o dono do schema.
/// </para>
/// </summary>
internal static class TenancySecuritySql
{
    public const string AppRole = "previta_app";

    public const string Up = """
        DO $$
        BEGIN
            IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'previta_app') THEN
                CREATE ROLE previta_app NOLOGIN;
            END IF;
        END
        $$;

        GRANT USAGE ON SCHEMA platform, identity, org, audit TO previta_app;
        GRANT SELECT, INSERT, UPDATE ON platform.tenants TO previta_app;
        GRANT SELECT, INSERT, UPDATE ON identity.users, identity.memberships, identity.sessions, identity.refresh_tokens TO previta_app;
        GRANT SELECT, INSERT, UPDATE ON org.companies TO previta_app;

        -- Auditoria append-only: a aplicação só insere; não lê, não altera, não apaga.
        GRANT INSERT ON audit.events TO previta_app;

        -- RLS: cada linha só é visível e gravável no tenant definido em app.tenant_id para a ligação.
        -- FORCE aplica a política também ao dono da tabela. Superutilizadores continuam a ignorá-la:
        -- a aplicação nunca deve ligar-se como superutilizador.
        ALTER TABLE org.companies ENABLE ROW LEVEL SECURITY;
        ALTER TABLE org.companies FORCE ROW LEVEL SECURITY;
        CREATE POLICY tenant_isolation ON org.companies
            USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
            WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);

        """;

    public const string Down = """
        DROP POLICY IF EXISTS tenant_isolation ON org.companies;
        ALTER TABLE org.companies NO FORCE ROW LEVEL SECURITY;
        ALTER TABLE org.companies DISABLE ROW LEVEL SECURITY;
        REVOKE ALL ON audit.events FROM previta_app;
        REVOKE ALL ON org.companies FROM previta_app;
        REVOKE ALL ON identity.users, identity.memberships, identity.sessions, identity.refresh_tokens FROM previta_app;
        """;
}
