namespace Previta.Infrastructure.Persistence.Sql;

/// <summary>
/// ADR-023: erros com referência para suporte. A aplicação lê e insere; cada organização só vê os seus pedidos e os
/// pedidos sem organização (ex.: login falhado) dos seus membros. Desde <c>ErrorReportsAnonymous</c>, também os
/// pedidos anónimos (sem organização nem utilizador, ex.: login de um email sem conta), que não pertencem a ninguém.
/// </summary>
internal static class ErrorReportsSql
{
    private const string CurrentTenant = "NULLIF(current_setting('app.tenant_id', true), '')::uuid";

    public const string Up = $"""
        GRANT USAGE ON SCHEMA ops TO previta_app;
        GRANT SELECT, INSERT ON ops.error_reports TO previta_app;

        ALTER TABLE ops.error_reports ENABLE ROW LEVEL SECURITY;
        ALTER TABLE ops.error_reports FORCE ROW LEVEL SECURITY;

        CREATE POLICY error_reports_insert ON ops.error_reports FOR INSERT
            WITH CHECK (tenant_id IS NULL OR tenant_id = {CurrentTenant});

        CREATE POLICY error_reports_read ON ops.error_reports FOR SELECT
            USING (
                tenant_id = {CurrentTenant}
                OR (tenant_id IS NULL AND user_id IN (
                    SELECT m.user_id FROM identity.memberships m WHERE m.tenant_id = {CurrentTenant})));
        """;

    public const string Down = """
        DROP POLICY IF EXISTS error_reports_read ON ops.error_reports;
        DROP POLICY IF EXISTS error_reports_insert ON ops.error_reports;
        ALTER TABLE ops.error_reports NO FORCE ROW LEVEL SECURITY;
        ALTER TABLE ops.error_reports DISABLE ROW LEVEL SECURITY;
        REVOKE ALL ON ops.error_reports FROM previta_app;
        REVOKE USAGE ON SCHEMA ops FROM previta_app;
        """;

    /// <summary>Os administradores vêem também os erros anónimos (só com uma organização activa).</summary>
    public const string AnonymousUp = $"""
        DROP POLICY error_reports_read ON ops.error_reports;
        CREATE POLICY error_reports_read ON ops.error_reports FOR SELECT
            USING (
                tenant_id = {CurrentTenant}
                OR (tenant_id IS NULL AND user_id IN (
                    SELECT m.user_id FROM identity.memberships m WHERE m.tenant_id = {CurrentTenant}))
                OR (tenant_id IS NULL AND user_id IS NULL AND {CurrentTenant} IS NOT NULL));
        """;

    public const string AnonymousDown = $"""
        DROP POLICY error_reports_read ON ops.error_reports;
        CREATE POLICY error_reports_read ON ops.error_reports FOR SELECT
            USING (
                tenant_id = {CurrentTenant}
                OR (tenant_id IS NULL AND user_id IN (
                    SELECT m.user_id FROM identity.memberships m WHERE m.tenant_id = {CurrentTenant})));
        """;
}
