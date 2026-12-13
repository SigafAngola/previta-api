namespace Previta.Infrastructure.Persistence.Sql;

/// <summary>
/// Permissões das tabelas de registo de empresas e de cobrança (ADR-017 revisto).
/// <c>org.company_logos</c> tem RLS por tenant, como <c>org.companies</c>. As tabelas de cobrança ficam no schema
/// platform sem RLS (relação PREVITA ↔ empresa, gerida pela equipa PREVITA); o acesso é decidido nos casos de uso.
/// A tabela de preços e as cobranças nunca são apagadas pela aplicação.
/// </summary>
internal static class BillingSecuritySql
{
    public const string Up = """
        GRANT SELECT, INSERT, UPDATE ON org.company_logos TO previta_app;
        GRANT SELECT, INSERT ON platform.billing_prices TO previta_app;
        GRANT SELECT, INSERT, UPDATE ON platform.subscriptions, platform.subscription_charges TO previta_app;

        ALTER TABLE org.company_logos ENABLE ROW LEVEL SECURITY;
        ALTER TABLE org.company_logos FORCE ROW LEVEL SECURITY;
        CREATE POLICY tenant_isolation ON org.company_logos
            USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
            WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
        """;

    public const string Down = """
        DROP POLICY IF EXISTS tenant_isolation ON org.company_logos;
        REVOKE ALL ON org.company_logos FROM previta_app;
        REVOKE ALL ON platform.billing_prices FROM previta_app;
        REVOKE ALL ON platform.subscriptions, platform.subscription_charges FROM previta_app;
        """;
}
