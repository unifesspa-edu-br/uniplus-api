namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.DocumentosDoResultado;

using AwesomeAssertions;

using Npgsql;

/// <summary>O que o banco deixa mudar num documento do resultado e nos arquivos dele, falando direto com o PostgreSQL.</summary>
[Trait("Category", "Integration")]
public sealed class DocumentosDoResultadoProtegidosTests(DocumentosDoResultadoGravadosDbFixture fixture)
    : IClassFixture<DocumentosDoResultadoGravadosDbFixture>
{
    private const string Documentos = "documentos_do_resultado";
    private const string Arquivos = "arquivos_do_resultado";
    private const string Assinantes = "assinantes_do_resultado";

    [Theory(DisplayName = "O banco aceita terminar a geração em cada situação final")]
    [InlineData("situacao = 'PRONTO', gerado_em = now(), updated_at = now()")]
    [InlineData("situacao = 'FALHOU', falha = 'TEMPO_ESGOTADO', updated_at = now()")]
    [InlineData("situacao = 'DESCARTADO', updated_at = now()")]
    public async Task Alterar_EmGeracaoParaSituacaoFinal_Aceita(string mudanca)
    {
        await using NpgsqlConnection conexao = await fixture.AbrirConexaoAsync();
        await using NpgsqlTransaction transacao = await conexao.BeginTransactionAsync();
        await using NpgsqlCommand comando = new($"UPDATE selecao.documentos_do_resultado SET {mudanca} WHERE situacao = 'EM_GERACAO'", conexao, transacao);

        (await comando.ExecuteNonQueryAsync()).Should().Be(1);

        await transacao.RollbackAsync();
    }

    [Fact(DisplayName = "O banco aceita substituir o documento pronto, e o substituído não volta a valer")]
    public async Task Alterar_ProntoParaSubstituido_AceitaENaoVolta()
    {
        await using NpgsqlConnection conexao = await fixture.AbrirConexaoAsync();
        await using NpgsqlTransaction transacao = await conexao.BeginTransactionAsync();
        await using NpgsqlCommand substituir = new(
            "UPDATE selecao.documentos_do_resultado SET situacao = 'SUBSTITUIDO', updated_at = now() WHERE situacao = 'PRONTO'", conexao, transacao);
        (await substituir.ExecuteNonQueryAsync()).Should().Be(1);
        await using NpgsqlCommand voltar = new(
            "UPDATE selecao.documentos_do_resultado SET situacao = 'PRONTO' WHERE situacao = 'SUBSTITUIDO'", conexao, transacao);

        (await FluentActions.Awaiting(() => voltar.ExecuteNonQueryAsync()).Should().ThrowAsync<PostgresException>())
            .Which.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);

        await transacao.RollbackAsync();
    }

    [Theory(DisplayName = "O banco recusa mudar qualquer outra coluna ao terminar a geração")]
    [InlineData("id = gen_random_uuid()")]
    [InlineData("processo_seletivo_id = gen_random_uuid()")]
    [InlineData("item_do_edital = 'outro-item'")]
    [InlineData("ciclo_do_item = 2")]
    [InlineData("calculo_id = gen_random_uuid()")]
    [InlineData("versao_configuracao_id = gen_random_uuid()")]
    [InlineData("resumo_dos_dados = repeat('0', 64)")]
    [InlineData("pedido_em = pedido_em - interval '1 minute'")]
    [InlineData("prazo_ate = prazo_ate + interval '1 minute'")]
    [InlineData("pedido_por_conta = 'outra-conta'")]
    [InlineData("pedido_por_nome = NULL")]
    [InlineData("created_at = created_at - interval '1 minute'")]
    public Task Alterar_OutraColunaAoTerminar_Recusa(string mudanca) =>
        ConferirRecusaAsync($"UPDATE selecao.documentos_do_resultado SET situacao = 'DESCARTADO', {mudanca} WHERE situacao = 'EM_GERACAO'", Documentos);

    [Fact(DisplayName = "O banco recusa mudar o documento que continua em geração")]
    public Task Alterar_SemTerminarAGeracao_Recusa() =>
        ConferirRecusaAsync("UPDATE selecao.documentos_do_resultado SET updated_at = now() WHERE situacao = 'EM_GERACAO'", Documentos);

    [Theory(DisplayName = "O banco recusa a troca de situação que não é o término da geração nem a substituição do pronto")]
    [InlineData("PRONTO", "situacao = 'EM_GERACAO', gerado_em = NULL")]
    [InlineData("PRONTO", "situacao = 'DESCARTADO', gerado_em = NULL")]
    [InlineData("PRONTO", "gerado_em = now()")]
    [InlineData("PRONTO", "situacao = 'SUBSTITUIDO', gerado_em = now()")]
    [InlineData("EM_GERACAO", "situacao = 'SUBSTITUIDO', gerado_em = now()")]
    [InlineData("FALHOU", "situacao = 'SUBSTITUIDO', falha = NULL, gerado_em = now()")]
    [InlineData("DESCARTADO", "situacao = 'SUBSTITUIDO', gerado_em = now()")]
    [InlineData("FALHOU", "situacao = 'EM_GERACAO', falha = NULL")]
    [InlineData("FALHOU", "situacao = 'PRONTO', falha = NULL, gerado_em = now()")]
    [InlineData("FALHOU", "falha = 'TEMPO_ESGOTADO'")]
    [InlineData("DESCARTADO", "situacao = 'EM_GERACAO'")]
    [InlineData("DESCARTADO", "situacao = 'PRONTO', gerado_em = now()")]
    public Task Alterar_TrocaDeSituacaoNaoPrevista_Recusa(string situacao, string mudanca) =>
        ConferirRecusaAsync($"UPDATE selecao.documentos_do_resultado SET {mudanca} WHERE situacao = '{situacao}'", Documentos);

    [Theory(DisplayName = "O banco recusa apagar ou esvaziar as três tabelas e alterar os arquivos e os assinantes, e as linhas continuam lá")]
    [InlineData("DELETE FROM selecao.documentos_do_resultado WHERE situacao = 'EM_GERACAO'", Documentos)]
    [InlineData("DELETE FROM selecao.documentos_do_resultado WHERE situacao = 'FALHOU'", Documentos)]
    [InlineData("TRUNCATE selecao.documentos_do_resultado CASCADE", Documentos)]
    [InlineData("UPDATE selecao.arquivos_do_resultado SET inscricao_ids = '{}'", Arquivos)]
    [InlineData("DELETE FROM selecao.arquivos_do_resultado", Arquivos)]
    [InlineData("TRUNCATE selecao.arquivos_do_resultado", Arquivos)]
    [InlineData("UPDATE selecao.assinantes_do_resultado SET nome = 'Pessoa Fictícia' WHERE causa IS NULL", Assinantes)]
    [InlineData("DELETE FROM selecao.assinantes_do_resultado", Assinantes)]
    [InlineData("TRUNCATE selecao.assinantes_do_resultado", Assinantes)]
    public async Task ApagarOuAlterar_TabelasProtegidas_RecusaEMantemAsLinhas(string sql, string tabela)
    {
        await ConferirRecusaAsync(sql, tabela);

        (await ContarAsync(Documentos), await ContarAsync(Arquivos), await ContarAsync(Assinantes)).Should().Be((4L, 2L, 8L));
    }

    private async Task ConferirRecusaAsync(string sql, string tabela)
    {
        await using NpgsqlConnection conexao = await fixture.AbrirConexaoAsync();
        await using NpgsqlCommand comando = new(sql, conexao);

        PostgresException erro = (await FluentActions.Awaiting(() => comando.ExecuteNonQueryAsync()).Should().ThrowAsync<PostgresException>()).Which;

        (erro.SqlState, erro.TableName, erro.ConstraintName).Should().Be((PostgresErrorCodes.CheckViolation, tabela, null));
    }

    private async Task<long> ContarAsync(string tabela)
    {
        await using NpgsqlConnection conexao = await fixture.AbrirConexaoAsync();
        await using NpgsqlCommand contagem = new($"SELECT count(*) FROM selecao.{tabela}", conexao);
        return (long)(await contagem.ExecuteScalarAsync())!;
    }
}
