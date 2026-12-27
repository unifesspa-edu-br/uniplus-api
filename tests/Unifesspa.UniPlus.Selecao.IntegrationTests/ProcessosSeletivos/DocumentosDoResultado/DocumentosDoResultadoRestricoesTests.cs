namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.DocumentosDoResultado;

using AwesomeAssertions;

using Npgsql;

using NpgsqlTypes;

/// <summary>
/// Cada caso copia uma linha gravada, muda as colunas indicadas em JSON e confere a restrição do banco que a recusa. O identificador
/// terminado em 39ff não existe em nenhuma tabela.
/// </summary>
[Trait("Category", "Integration")]
public sealed class DocumentosDoResultadoRestricoesTests(DocumentosDoResultadoGravadosDbFixture fixture)
    : IClassFixture<DocumentosDoResultadoGravadosDbFixture>
{
    private const string Documentos = "documentos_do_resultado";
    private const string Arquivos = "arquivos_do_resultado";
    private const string Assinantes = "assinantes_do_resultado";
    private const string Apta = "causa IS NULL";
    private const string DeFora = "causa IS NOT NULL";
    private const string EmGeracao = "situacao = 'EM_GERACAO'";
    private const string Pronto = "situacao = 'PRONTO'";
    private const string DaClassificacao = "anexo = 'CLASSIFICACAO'";
    private const string Inexistente = "\"0193d7c0-0000-7000-8000-0000000039ff\"";
    private const string NovoId = $"\"id\": {Inexistente}";
    private const string Novo = $"{NovoId}, \"resumo_dos_dados\": \"0000000000000000000000000000000000000000000000000000000000000000\"";

    [Theory(DisplayName = "O banco recusa o documento do resultado fora das restrições, repetido ou de outro item")]
    [InlineData(EmGeracao, $$"""{{{Novo}}, "situacao": "OUTRA"}""", "ck_documentos_do_resultado_situacao")]
    [InlineData(EmGeracao, $$"""{{{Novo}}, "falha": "TEMPO_ESGOTADO"}""", "ck_documentos_do_resultado_falha_da_situacao")]
    [InlineData(EmGeracao, $$"""{{{Novo}}, "situacao": "FALHOU"}""", "ck_documentos_do_resultado_falha_da_situacao")]
    [InlineData(EmGeracao, $$"""{{{Novo}}, "situacao": "FALHOU", "falha": "OUTRA"}""", "ck_documentos_do_resultado_falha")]
    [InlineData(EmGeracao, $$"""{{{Novo}}, "gerado_em": "2027-01-22T14:30:00Z"}""", "ck_documentos_do_resultado_gerado_em")]
    [InlineData(EmGeracao, $$"""{{{Novo}}, "situacao": "PRONTO"}""", "ck_documentos_do_resultado_gerado_em")]
    [InlineData(EmGeracao, $$"""{{{Novo}}, "pedido_em": "2027-01-22T14:30:00Z", "prazo_ate": "2027-01-22T14:30:00Z"}""", "ck_documentos_do_resultado_prazo")]
    [InlineData(EmGeracao, $$"""{{{NovoId}}, "resumo_dos_dados": "abc"}""", "ck_documentos_do_resultado_resumo")]
    [InlineData(EmGeracao, "{\"resumo_dos_dados\": \"0000000000000000000000000000000000000000000000000000000000000000\"}", "pk_documentos_do_resultado")]
    [InlineData(EmGeracao, $$"""{{{NovoId}}}""", "ux_documentos_do_resultado_calculo_vigente")]
    [InlineData(Pronto, $$"""{{{Novo}}}""", "ux_documentos_do_resultado_calculo_vigente")]
    [InlineData(EmGeracao, $$"""{{{Novo}}, "calculo_id": {{Inexistente}}, "situacao": "DESCARTADO"}""", "fk_documentos_do_resultado_calculo")]
    [InlineData(EmGeracao, $$"""{{{Novo}}, "processo_seletivo_id": {{Inexistente}}, "calculo_id": null, "chamada_id": {{Inexistente}}}""", "fk_documentos_do_resultado_processo")]
    [InlineData(EmGeracao, $$"""{{{Novo}}, "versao_configuracao_id": {{Inexistente}}, "situacao": "DESCARTADO"}""", "fk_documentos_do_resultado_versao")]
    [InlineData(EmGeracao, $$"""{{{Novo}}, "chamada_id": {{Inexistente}}}""", "ck_documentos_do_resultado_origem")]
    [InlineData(EmGeracao, $$"""{{{Novo}}, "calculo_id": null}""", "ck_documentos_do_resultado_origem")]
    [InlineData(EmGeracao, $$"""{{{Novo}}, "ciclo_do_item": 0}""", "ck_documentos_do_resultado_ciclo")]
    [InlineData(EmGeracao, $$"""{{{Novo}}, "versao_do_modelo": 0}""", "ck_documentos_do_resultado_versao_do_modelo")]
    [InlineData(EmGeracao, $$"""{{{Novo}}, "item_do_edital": "outro-item"}""", "fk_documentos_do_resultado_calculo")]
    [InlineData(EmGeracao, $$"""{{{Novo}}, "ciclo_do_item": 2}""", "fk_documentos_do_resultado_calculo")]
    public Task Inserir_Documento_RecusaPeloNomeDaRestricao(string linha, string mudancas, string restricao) =>
        ConferirRecusaAsync(Documentos, linha, mudancas, restricao);

    [Theory(DisplayName = "O banco recusa o arquivo do resultado fora das restrições, repetido ou sem registro no armazenamento")]
    [InlineData($$"""{{{NovoId}}, "anexo": "OUTRO"}""", "ck_arquivos_do_resultado_anexo")]
    [InlineData($$"""{{{NovoId}}, "formato": "DOCX"}""", "ck_arquivos_do_resultado_formato")]
    [InlineData($$"""{{{NovoId}}, "parte": 0}""", "ck_arquivos_do_resultado_parte")]
    [InlineData($$"""{{{NovoId}}, "parte": 2}""", "ck_arquivos_do_resultado_parte")]
    [InlineData($$"""{{{NovoId}}, "parte": 2, "total_de_partes": 2}""", "ux_arquivos_do_resultado_documento_a_publicar")]
    [InlineData($$"""{{{NovoId}}, "documento_a_publicar_id": {{Inexistente}}}""", "ux_arquivos_do_resultado_documento_anexo_formato_parte")]
    [InlineData($$"""{{{NovoId}}, "parte": 2, "total_de_partes": 2, "documento_a_publicar_id": {{Inexistente}}}""", "fk_arquivos_do_resultado_documento_a_publicar")]
    public Task Inserir_Arquivo_RecusaPeloNomeDaRestricao(string mudancas, string restricao) =>
        ConferirRecusaAsync(Arquivos, DaClassificacao, mudancas, restricao);

    [Theory(DisplayName = "O banco recusa o assinante fora das restrições, repetido, sem documento, ou com pessoa e causa ao mesmo tempo")]
    [InlineData(DeFora, $$"""{{{NovoId}}, "posicao": 0}""", "ck_assinantes_do_resultado_posicao")]
    [InlineData(DeFora, $$"""{{{NovoId}}, "posicao": 3, "causa": "OUTRA"}""", "ck_assinantes_do_resultado_causa")]
    [InlineData(DeFora, $$"""{{{NovoId}}, "posicao": 3, "causa": null}""", "ck_assinantes_do_resultado_pessoa_ou_causa")]
    [InlineData(DeFora, $$"""{{{NovoId}}, "posicao": 3, "nome": "Pessoa Fictícia"}""", "ck_assinantes_do_resultado_pessoa_ou_causa")]
    [InlineData(Apta, $$"""{{{NovoId}}, "posicao": 3, "causa": "INATIVO"}""", "ck_assinantes_do_resultado_pessoa_ou_causa")]
    [InlineData(Apta, $$"""{{{NovoId}}, "posicao": 3, "codigo_da_conta": null}""", "ck_assinantes_do_resultado_pessoa_ou_causa")]
    [InlineData(Apta, $$"""{{{NovoId}}, "posicao": 3, "nome": null}""", "ck_assinantes_do_resultado_pessoa_ou_causa")]
    [InlineData(Apta, "{\"posicao\": 3}", "pk_assinantes_do_resultado")]
    [InlineData(Apta, $$"""{{{NovoId}}}""", "ux_assinantes_do_resultado_documento_posicao")]
    [InlineData(Apta, $$"""{{{NovoId}}, "documento_do_resultado_id": {{Inexistente}}}""", "fk_assinantes_do_resultado_documento")]
    public Task Inserir_Assinante_RecusaPeloNomeDaRestricao(string linha, string mudancas, string restricao) =>
        ConferirRecusaAsync(Assinantes, linha, mudancas, restricao);

    [Fact(DisplayName = "O banco recusa a planilha ODS fora do anexo do resultado")]
    public Task Inserir_PlanilhaQueNaoEAnexoDoResultado_RecusaPeloNomeDaRestricao() => ConferirRecusaAsync(
        "documentos_a_publicar", "finalidade = 'ANEXO_DO_RESULTADO'", $$"""{{{NovoId}}, "formato": "ODS", "finalidade": "DOCUMENTO_DE_ATO"}""",
        "ck_documentos_a_publicar_planilha_gerada");

    [Fact(DisplayName = "O banco recusa o arquivo de um documento do resultado que não existe")]
    public async Task Inserir_ArquivoSemDocumentoDoResultado_Recusa()
    {
        await using NpgsqlConnection conexao = await fixture.AbrirConexaoAsync();
        await using NpgsqlCommand comando = new("""
            INSERT INTO selecao.arquivos_do_resultado
                (id, documento_do_resultado_id, anexo, formato, parte, total_de_partes, documento_a_publicar_id, inscricao_ids)
            SELECT gen_random_uuid(), gen_random_uuid(), 'CLASSIFICACAO', d.formato, 1, 1, d.id, '{}'::uuid[]
            FROM selecao.documentos_a_publicar AS d
            WHERE d.finalidade = 'ANEXO_DO_RESULTADO'
                AND NOT EXISTS (SELECT 1 FROM selecao.arquivos_do_resultado AS a WHERE a.documento_a_publicar_id = d.id)
            """, conexao);

        (await FluentActions.Awaiting(() => comando.ExecuteNonQueryAsync()).Should().ThrowAsync<PostgresException>())
            .Which.ConstraintName.Should().Be("fk_arquivos_do_resultado_documento");
    }

    [Fact(DisplayName = "O banco recusa apagar o registro no armazenamento de um arquivo do resultado")]
    public async Task Apagar_RegistroDoArquivo_Recusa()
    {
        await using NpgsqlConnection conexao = await fixture.AbrirConexaoAsync();
        await using NpgsqlCommand comando = new("""
            DELETE FROM selecao.documentos_a_publicar WHERE id IN (SELECT documento_a_publicar_id FROM selecao.arquivos_do_resultado)
            """, conexao);

        (await FluentActions.Awaiting(() => comando.ExecuteNonQueryAsync()).Should().ThrowAsync<PostgresException>())
            .Which.ConstraintName.Should().Be("fk_arquivos_do_resultado_documento_a_publicar");
    }

    private async Task ConferirRecusaAsync(string tabela, string linha, string mudancas, string restricao)
    {
        await using NpgsqlConnection conexao = await fixture.AbrirConexaoAsync();
        await using NpgsqlCommand comando = new($"""
            INSERT INTO selecao.{tabela}
            SELECT (jsonb_populate_record(gravado, @mudancas)).* FROM selecao.{tabela} AS gravado WHERE {linha} LIMIT 1
            """, conexao);
        comando.Parameters.AddWithValue("mudancas", NpgsqlDbType.Jsonb, mudancas);

        (await FluentActions.Awaiting(() => comando.ExecuteNonQueryAsync()).Should().ThrowAsync<PostgresException>())
            .Which.ConstraintName.Should().Be(restricao);
    }
}
