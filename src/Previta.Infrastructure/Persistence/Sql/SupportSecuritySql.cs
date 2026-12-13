namespace Previta.Infrastructure.Persistence.Sql;

/// <summary>
/// Permissões e Row-Level Security das tabelas de suporte (ADR-019 e ADR-021).
/// Cada linha é visível no seu tenant; agentes de suporte da plataforma vêem todos os tenants porque a ligação
/// tem <c>app.support_scope = 'all'</c>, definido pelo interceptor a partir da permissão autenticada.
/// Tickets nunca são apagados pela aplicação.
/// </summary>
internal static class SupportSecuritySql
{
    private const string Policy = """
        (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid
         OR current_setting('app.support_scope', true) = 'all')
        """;

    public const string Up = $"""
        GRANT USAGE ON SCHEMA support TO previta_app;
        GRANT SELECT, INSERT, UPDATE ON support.tickets TO previta_app;
        GRANT SELECT, INSERT ON support.ticket_messages TO previta_app;
        GRANT USAGE ON SEQUENCE support.ticket_numbers TO previta_app;

        ALTER TABLE support.tickets ENABLE ROW LEVEL SECURITY;
        ALTER TABLE support.tickets FORCE ROW LEVEL SECURITY;
        CREATE POLICY tenant_isolation ON support.tickets USING {Policy} WITH CHECK {Policy};

        ALTER TABLE support.ticket_messages ENABLE ROW LEVEL SECURITY;
        ALTER TABLE support.ticket_messages FORCE ROW LEVEL SECURITY;
        CREATE POLICY tenant_isolation ON support.ticket_messages USING {Policy} WITH CHECK {Policy};
        """;

    public const string Down = """
        DROP POLICY IF EXISTS tenant_isolation ON support.ticket_messages;
        DROP POLICY IF EXISTS tenant_isolation ON support.tickets;
        REVOKE ALL ON support.ticket_messages, support.tickets FROM previta_app;
        REVOKE ALL ON SEQUENCE support.ticket_numbers FROM previta_app;
        REVOKE USAGE ON SCHEMA support FROM previta_app;
        """;
}
