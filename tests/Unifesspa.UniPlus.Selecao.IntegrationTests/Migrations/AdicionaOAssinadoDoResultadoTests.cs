namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

public sealed class AdicionaOAssinadoDoResultadoTests : IAsyncLifetime, IDisposable
{
    private readonly BancoParadoNaMigrationAnterior _banco = new("AdicionaOAssinadoDoResultado");

    public async Task InitializeAsync()
    {
        await _banco.InitializeAsync();
        await _banco.ExecutarSqlAsync(InserirDocumentos);
    }

    public Task DisposeAsync() => _banco.DisposeAsync();
    public void Dispose() => _banco.Dispose();

    [Fact(DisplayName = "A migração preserva os documentos e deixa a referência vazia")]
    public async Task Migration_ComDocumentosAnteriores_PreservaDados()
    {
        string[] antes = await LerDocumentosAsync("to_jsonb(d)");
        antes.Should().HaveCount(2);
        await _banco.Contexto.PrepararOBancoAsync([typeof(SelecaoContribuicao).Assembly]);
        (await LerDocumentosAsync("to_jsonb(d) - 'arquivo_gerado_id'")).Should().Equal(antes);
        (await _banco.ContarAsync("SELECT count(*) FROM selecao.documentos_a_publicar WHERE arquivo_gerado_id IS NULL"))
            .Should().Be(2);
    }

    [Fact(DisplayName = "A lista assinada em PDF pode apontar para o arquivo gerado")]
    public async Task Migration_ComListaAssinadaEmPdf_AceitaReferencia()
    {
        await _banco.Contexto.PrepararOBancoAsync([typeof(SelecaoContribuicao).Assembly]);
        await _banco.ExecutarSqlAsync(InserirLista("LISTA_ASSINADA", "PDF", "'10000000-0000-0000-0000-000000000001'"));
        (await _banco.ContarAsync("""
            SELECT count(*) FROM selecao.documentos_a_publicar
            WHERE finalidade = 'LISTA_ASSINADA' AND formato = 'PDF'
              AND arquivo_gerado_id = '10000000-0000-0000-0000-000000000001'
            """)).Should().Be(1);
    }

    [Theory(DisplayName = "O banco recusa uma lista assinada ou referência inválida")]
    [InlineData("LISTA_ASSINADA", "PDF", "NULL", "ck_documentos_a_publicar_arquivo_gerado")]
    [InlineData("DOCUMENTO_DO_EDITAL", "PDF", "'10000000-0000-0000-0000-000000000001'", "ck_documentos_a_publicar_arquivo_gerado")]
    [InlineData("LISTA_ASSINADA", "ODS", "'10000000-0000-0000-0000-000000000001'", "ck_documentos_a_publicar_lista_assinada_pdf")]
    [InlineData("LISTA_ASSINADA", "PDF", "'10000000-0000-0000-0000-000000000099'", "fk_documentos_a_publicar_arquivo_gerado")]
    public async Task Migration_ComReferenciaOuListaInvalida_Recusa(string finalidade, string formato, string gerado, string restricao)
    {
        await _banco.Contexto.PrepararOBancoAsync([typeof(SelecaoContribuicao).Assembly]);
        Func<Task> inserir = () => _banco.ExecutarSqlAsync(InserirLista(finalidade, formato, gerado));
        PostgresException erro = (await inserir.Should().ThrowAsync<PostgresException>()).Which;
        erro.ConstraintName.Should().Be(restricao);
    }

    private Task<string[]> LerDocumentosAsync(string expressao) => _banco.LerStringsAsync(
        $"SELECT ({expressao})::text FROM selecao.documentos_a_publicar d ORDER BY id");

    private static string InserirLista(string finalidade, string formato, string gerado) => $$"""
        INSERT INTO selecao.documentos_a_publicar
            (id, processo_seletivo_id, finalidade, formato, nome_arquivo, object_key, situacao,
             expira_em, created_at, arquivo_gerado_id)
        VALUES (gen_random_uuid(), '20000000-0000-0000-0000-000000000001', '{{finalidade}}', '{{formato}}',
                'documento.pdf', 'documento', 'PENDENTE', now(), now(), {{gerado}})
        """;

    private const string InserirDocumentos = """
        INSERT INTO selecao.documentos_a_publicar
            (id, processo_seletivo_id, finalidade, formato, nome_arquivo, object_key, situacao,
             expira_em, created_at, confirmado_em, object_key_confirmado, tamanho_bytes, hash_sha256)
        VALUES
            ('10000000-0000-0000-0000-000000000001', '20000000-0000-0000-0000-000000000001',
             'ANEXO_DO_RESULTADO', 'PDF', 'resultado.pdf', 'resultado', 'CONFIRMADO',
             now(), now(), now(), 'resultado-confirmado', 100, repeat('a', 64)),
            ('10000000-0000-0000-0000-000000000002', '20000000-0000-0000-0000-000000000001',
             'DOCUMENTO_DO_EDITAL', 'PDF', 'edital.pdf', 'edital', 'PENDENTE',
             now(), now(), NULL, NULL, NULL, NULL)
        """;
}
