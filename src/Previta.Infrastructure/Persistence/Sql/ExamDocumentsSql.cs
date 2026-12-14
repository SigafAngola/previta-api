namespace Previta.Infrastructure.Persistence.Sql;

/// <summary>
/// Comprovativos dos exames com RLS por tenant, como o resto de <c>clinical</c>. A aplicação lê, insere e
/// substitui (UPDATE); nunca apaga (o comprovativo fica guardado para a IGT).
/// </summary>
internal static class ExamDocumentsSql
{
    private const string Policy = "tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid";

    public const string Up = $"""
        GRANT SELECT, INSERT, UPDATE ON clinical.exam_documents TO previta_app;
        ALTER TABLE clinical.exam_documents ENABLE ROW LEVEL SECURITY;
        ALTER TABLE clinical.exam_documents FORCE ROW LEVEL SECURITY;
        CREATE POLICY tenant_isolation ON clinical.exam_documents USING ({Policy}) WITH CHECK ({Policy});
        """;

    public const string Down = """
        DROP POLICY IF EXISTS tenant_isolation ON clinical.exam_documents;
        REVOKE ALL ON clinical.exam_documents FROM previta_app;
        """;
}
