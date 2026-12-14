namespace Previta.Infrastructure.Persistence.Sql;

/// <summary>
/// ADR-025: tabelas clínicas com RLS por tenant, como as de <c>org</c>. A aplicação lê, insere e altera; só os
/// exames complementares podem ser apagados (retirar um pedido ainda sem resultado). Nomes do catálogo únicos
/// por tenant sem distinguir maiúsculas.
/// </summary>
internal static class ClinicalSql
{
    private const string Policy = "tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid";

    public const string Up = $"""
        GRANT USAGE ON SCHEMA clinical TO previta_app;
        GRANT SELECT, INSERT, UPDATE ON clinical.exam_types TO previta_app;
        GRANT SELECT, INSERT, UPDATE ON clinical.exams TO previta_app;
        GRANT SELECT, INSERT, UPDATE, DELETE ON clinical.exam_items TO previta_app;

        CREATE UNIQUE INDEX ux_exam_types_tenant_name ON clinical.exam_types (tenant_id, lower(name));

        ALTER TABLE clinical.exam_types ENABLE ROW LEVEL SECURITY;
        ALTER TABLE clinical.exam_types FORCE ROW LEVEL SECURITY;
        CREATE POLICY tenant_isolation ON clinical.exam_types USING ({Policy}) WITH CHECK ({Policy});

        ALTER TABLE clinical.exams ENABLE ROW LEVEL SECURITY;
        ALTER TABLE clinical.exams FORCE ROW LEVEL SECURITY;
        CREATE POLICY tenant_isolation ON clinical.exams USING ({Policy}) WITH CHECK ({Policy});

        ALTER TABLE clinical.exam_items ENABLE ROW LEVEL SECURITY;
        ALTER TABLE clinical.exam_items FORCE ROW LEVEL SECURITY;
        CREATE POLICY tenant_isolation ON clinical.exam_items USING ({Policy}) WITH CHECK ({Policy});
        """;

    public const string Down = """
        DROP POLICY IF EXISTS tenant_isolation ON clinical.exam_items;
        DROP POLICY IF EXISTS tenant_isolation ON clinical.exams;
        DROP POLICY IF EXISTS tenant_isolation ON clinical.exam_types;
        DROP INDEX IF EXISTS clinical.ux_exam_types_tenant_name;
        REVOKE ALL ON clinical.exam_items FROM previta_app;
        REVOKE ALL ON clinical.exams FROM previta_app;
        REVOKE ALL ON clinical.exam_types FROM previta_app;
        REVOKE USAGE ON SCHEMA clinical FROM previta_app;
        """;
}
