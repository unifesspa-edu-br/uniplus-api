namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Npgsql;

using NpgsqlTypes;

/// <summary>
/// Cada caso copia uma linha gravada, muda as colunas indicadas em JSON e confere a restrição do banco que a recusa. O identificador
/// terminado em 39ff não existe em nenhuma tabela.
/// </summary>
[Trait("Category", "Integration")]
public sealed class CalculosDaClassificacaoRestricoesTests(CalculoGravadoDbFixture fixture) : IClassFixture<CalculoGravadoDbFixture>
{
    [Theory]
    [InlineData("true", """{"ciclo_do_item": 0}""", "ck_calculos_da_classificacao_ciclo")]
    [InlineData("true", """{"numero_do_calculo": 0}""", "ck_calculos_da_classificacao_numero")]
    [InlineData("true", """{"versao_do_calculo": 0}""", "ck_calculos_da_classificacao_versao_do_calculo")]
    [InlineData("true", """{"situacao": "INVALIDA"}""", "ck_calculos_da_classificacao_situacao")]
    [InlineData("true", """{"resumo_das_entradas": "ABC"}""", "ck_calculos_da_classificacao_resumo_das_entradas")]
    [InlineData("true", """{"resumo_do_resultado": "ABC"}""", "ck_calculos_da_classificacao_resumo_do_resultado")]
    [InlineData("true", "{}", "pk_calculos_da_classificacao")]
    [InlineData("true", """{"id": "0193d7c0-0000-7000-8000-0000000039ff"}""", "ux_calculos_da_classificacao_numero")]
    [InlineData("true", """{"id": "0193d7c0-0000-7000-8000-0000000039ff", "numero_do_calculo": 9, "versao_configuracao_id": "0193d7c0-0000-7000-8000-0000000039ff"}""", "fk_calculos_da_classificacao_versao")]
    public Task Inserir_Calculos_RecusaPeloNomeDaRestricao(string linha, string mudancas, string restricao) =>
        ExigirRecusaAsync("calculos_da_classificacao", linha, mudancas, restricao);

    [Theory]
    [InlineData("true", """{"situacao": "INVALIDA"}""", "ck_ofertas_do_calculo_situacao")]
    [InlineData("true", "{}", "pk_ofertas_do_calculo")]
    [InlineData("true", """{"calculo_id": "0193d7c0-0000-7000-8000-0000000039ff"}""", "fk_ofertas_do_calculo_calculo")]
    public Task Inserir_Ofertas_RecusaPeloNomeDaRestricao(string linha, string mudancas, string restricao) =>
        ExigirRecusaAsync("ofertas_do_calculo", linha, mudancas, restricao);

    [Theory]
    [InlineData("modalidade = 'AC'", """{"preenchidas": 3, "sem_candidato": -1}""", "ck_vagas_da_oferta_no_calculo_quantidades")]
    [InlineData("modalidade = 'AC'", """{"ofertadas": 3}""", "ck_vagas_da_oferta_no_calculo_soma")]
    [InlineData("modalidade = 'AC'", """{"ofertadas": 3, "em_disputa": 1}""", "ck_vagas_da_oferta_no_calculo_modalidade_da_disputa")]
    [InlineData("modalidade = 'AC'", """{"modalidade_utilizada_na_disputa": "AC"}""", "ck_vagas_da_oferta_no_calculo_modalidade_da_disputa")]
    [InlineData("modalidade = 'AC'", """{"ofertadas": 4, "sem_candidato": 1, "nao_calculadas": 1}""", "ck_vagas_da_oferta_no_calculo_nao_calculadas")]
    [InlineData("modalidade = 'AC'", """{"ofertadas": 4, "em_disputa": 1, "sem_candidato": 1, "modalidade_utilizada_na_disputa": "AC"}""", "ck_vagas_da_oferta_no_calculo_em_disputa")]
    [InlineData("modalidade = 'AC'", "{}", "pk_vagas_da_oferta_no_calculo")]
    [InlineData("modalidade = 'AC'", """{"oferta_curso_origem_id": "0193d7c0-0000-7000-8000-0000000039ff"}""", "fk_vagas_da_oferta_no_calculo_oferta")]
    public Task Inserir_Vagas_RecusaPeloNomeDaRestricao(string linha, string mudancas, string restricao) =>
        ExigirRecusaAsync("vagas_da_oferta_no_calculo", linha, mudancas, restricao);

    [Theory]
    [InlineData("posicao = 1", """{"numero_da_opcao": 0}""", "ck_participacoes_na_classificacao_opcao")]
    [InlineData("posicao = 1", """{"modalidades": []}""", "ck_participacoes_na_classificacao_modalidades")]
    [InlineData("posicao = 1", """{"situacao": "INVALIDA"}""", "ck_participacoes_na_classificacao_situacao")]
    [InlineData("posicao = 1", """{"nota_final": -1}""", "ck_participacoes_na_classificacao_notas")]
    [InlineData("posicao = 1", """{"nota_sem_acrescimo": -1}""", "ck_participacoes_na_classificacao_notas")]
    [InlineData("posicao = 1", """{"posicao": 0}""", "ck_participacoes_na_classificacao_posicao")]
    [InlineData("posicao = 1", """{"empate_sem_criterio": 0}""", "ck_participacoes_na_classificacao_empate")]
    [InlineData("posicao = 1", """{"nota_final": null}""", "ck_participacoes_na_classificacao_classificavel")]
    [InlineData("posicao = 1", """{"nota_sem_acrescimo": null}""", "ck_participacoes_na_classificacao_classificavel")]
    [InlineData("posicao = 1", """{"acrescimo_aplicado": null}""", "ck_participacoes_na_classificacao_classificavel")]
    [InlineData("posicao = 1", """{"posicao": null}""", "ck_participacoes_na_classificacao_classificavel")]
    [InlineData("posicao = 1", """{"em_disputa_pela_ultima_vaga": true}""", "ck_participacoes_na_classificacao_disputa")]
    [InlineData("posicao = 1", """{"oferta_curso_origem_id": "0193d7c0-0000-7000-8000-0000000039ff"}""", "ux_participacoes_na_classificacao_opcao")]
    [InlineData("posicao = 1", """{"inscricao_id": "0193d7c0-0000-7000-8000-0000000039ff"}""", "ux_participacoes_na_classificacao_posicao")]
    [InlineData("posicao = 1", """{"inscricao_id": "0193d7c0-0000-7000-8000-0000000039ff", "posicao": 99}""", "fk_participacoes_na_classificacao_inscricao")]
    [InlineData("posicao = 1", """{"oferta_curso_origem_id": "0193d7c0-0000-7000-8000-0000000039ff", "numero_da_opcao": 2}""", "fk_participacoes_na_classificacao_oferta")]
    [InlineData("posicao = 1", "{}", "pk_participacoes_na_classificacao")]
    [InlineData("situacao = 'ELIMINADA'", """{"nota_final": 1}""", "ck_participacoes_na_classificacao_eliminada")]
    [InlineData("situacao = 'ELIMINADA'", """{"nota_sem_acrescimo": 1}""", "ck_participacoes_na_classificacao_eliminada")]
    [InlineData("situacao = 'ELIMINADA'", """{"acrescimo_aplicado": false}""", "ck_participacoes_na_classificacao_eliminada")]
    [InlineData("situacao = 'ELIMINADA'", """{"posicao": 9}""", "ck_participacoes_na_classificacao_eliminada")]
    [InlineData("situacao = 'ELIMINADA'", """{"empate_sem_criterio": 1}""", "ck_participacoes_na_classificacao_eliminada")]
    [InlineData("situacao = 'ELIMINADA'", """{"em_disputa_pela_ultima_vaga": true, "empate_sem_criterio": 1}""", "ck_participacoes_na_classificacao_eliminada")]
    public Task Inserir_Participacoes_RecusaPeloNomeDaRestricao(string linha, string mudancas, string restricao) =>
        ExigirRecusaAsync("participacoes_na_classificacao", linha, mudancas, restricao);

    [Theory]
    [InlineData("situacao = 'ELIMINADA'", """{"situacao": "INVALIDA"}""", "ck_edicoes_comparadas_na_nota_situacao")]
    [InlineData("usada", """{"motivo_da_escolha": "INVALIDO", "area_do_desempate": null}""", "ck_edicoes_comparadas_na_nota_motivo")]
    [InlineData("situacao = 'ELIMINADA'", """{"valor_comparado": -1}""", "ck_edicoes_comparadas_na_nota_valor")]
    [InlineData("situacao = 'ELIMINADA'", """{"valor_comparado": null}""", "ck_edicoes_comparadas_na_nota_valor_ausente")]
    [InlineData("situacao = 'SEM_RESULTADO'", """{"valor_comparado": 1}""", "ck_edicoes_comparadas_na_nota_valor_ausente")]
    [InlineData("situacao = 'SEM_RESULTADO'", """{"faltou_a_redacao": true}""", "ck_edicoes_comparadas_na_nota_redacao")]
    [InlineData("usada", """{"faltou_a_redacao": true}""", "ck_edicoes_comparadas_na_nota_redacao")]
    [InlineData("usada", """{"situacao_redacao": "AUSENTE"}""", "ck_edicoes_comparadas_na_nota_redacao")]
    [InlineData("usada", """{"nota_redacao": null}""", "ck_edicoes_comparadas_na_nota_areas")]
    [InlineData("usada", """{"situacao_matematica": null}""", "ck_edicoes_comparadas_na_nota_areas")]
    [InlineData("situacao = 'SEM_RESULTADO'", """{"nota_linguagens": 1}""", "ck_edicoes_comparadas_na_nota_areas")]
    [InlineData("situacao = 'SEM_RESULTADO'", """{"situacao_ciencias_humanas": "PRESENTE"}""", "ck_edicoes_comparadas_na_nota_areas")]
    [InlineData("usada", """{"nota_ciencias_da_natureza": -0.001}""", "ck_edicoes_comparadas_na_nota_notas_das_areas")]
    [InlineData("usada", """{"nota_matematica": 1000.001}""", "ck_edicoes_comparadas_na_nota_notas_das_areas")]
    [InlineData("usada", """{"situacao_linguagens": "INVALIDA"}""", "ck_edicoes_comparadas_na_nota_situacoes_das_areas")]
    [InlineData("situacao = 'ELIMINADA'", """{"usada": true, "motivo_da_escolha": "MAIOR_NOTA"}""", "ck_edicoes_comparadas_na_nota_usada")]
    [InlineData("situacao = 'ELIMINADA'", """{"motivo_da_escolha": "MAIOR_NOTA"}""", "ck_edicoes_comparadas_na_nota_motivo_da_usada")]
    [InlineData("motivo_da_escolha = 'SO_UMA_EDICAO_VALIDA'", """{"motivo_da_escolha": null}""", "ck_edicoes_comparadas_na_nota_motivo_da_usada")]
    [InlineData("motivo_da_escolha = 'SO_UMA_EDICAO_VALIDA'", """{"area_do_desempate": "REDACAO"}""", "ck_edicoes_comparadas_na_nota_area")]
    [InlineData("motivo_da_escolha = 'DESEMPATE_POR_AREA'", """{"area_do_desempate": null}""", "ck_edicoes_comparadas_na_nota_area")]
    [InlineData("usada", "{}", "pk_edicoes_comparadas_na_nota")]
    [InlineData("usada", """{"edicao_codigo": "1999"}""", "ux_edicoes_comparadas_na_nota_usada")]
    [InlineData("usada", """{"inscricao_id": "0193d7c0-0000-7000-8000-0000000039ff"}""", "fk_edicoes_comparadas_na_nota_participacao")]
    public Task Inserir_Edicoes_RecusaPeloNomeDaRestricao(string linha, string mudancas, string restricao) =>
        ExigirRecusaAsync("edicoes_comparadas_na_nota", linha, mudancas, restricao);

    [Theory]
    [InlineData("true", """{"posicao_da_regra": -1}""", "ck_eliminacoes_da_classificacao_posicao")]
    [InlineData("true", "{}", "pk_eliminacoes_da_classificacao")]
    [InlineData("true", """{"edicao_codigo": "1999"}""", "fk_eliminacoes_da_classificacao_edicao")]
    public Task Inserir_Eliminacoes_RecusaPeloNomeDaRestricao(string linha, string mudancas, string restricao) =>
        ExigirRecusaAsync("eliminacoes_da_classificacao", linha, mudancas, restricao);

    [Theory]
    [InlineData("true", """{"ordem_do_preenchimento": 0}""", "ck_classificados_nas_vagas_ordem")]
    [InlineData("true", """{"oferta_curso_origem_id": "0193d7c0-0000-7000-8000-0000000039ff"}""", "pk_classificados_nas_vagas")]
    [InlineData("true", """{"inscricao_id": "0193d7c0-0000-7000-8000-0000000039ff"}""", "ux_classificados_nas_vagas_ordem")]
    [InlineData("true", """{"inscricao_id": "0193d7c0-0000-7000-8000-0000000039ff", "ordem_do_preenchimento": 99}""", "fk_classificados_nas_vagas_participacao")]
    public Task Inserir_Classificados_RecusaPeloNomeDaRestricao(string linha, string mudancas, string restricao) =>
        ExigirRecusaAsync("classificados_nas_vagas", linha, mudancas, restricao);

    [Theory]
    [InlineData("true", """{"colocacao": 0}""", "ck_colocacoes_na_lista_de_espera_colocacao")]
    [InlineData("true", """{"inscricao_id": "0193d7c0-0000-7000-8000-0000000039ff"}""", "pk_colocacoes_na_lista_de_espera")]
    [InlineData("true", """{"colocacao": 99}""", "ux_colocacoes_na_lista_de_espera_inscricao")]
    [InlineData("true", """{"inscricao_id": "0193d7c0-0000-7000-8000-0000000039ff", "colocacao": 99}""", "fk_colocacoes_na_lista_de_espera_participacao")]
    [InlineData("true", """{"modalidade": "FORA_DA_OFERTA"}""", "fk_colocacoes_na_lista_de_espera_vaga")]
    public Task Inserir_Colocacoes_RecusaPeloNomeDaRestricao(string linha, string mudancas, string restricao) =>
        ExigirRecusaAsync("colocacoes_na_lista_de_espera", linha, mudancas, restricao);

    [Theory]
    [InlineData("true", """{"sentido": "INVALIDO", "tem_vaga": false}""", "ck_inscricoes_no_calculo_sentido")]
    [InlineData("true", """{"resumo_da_situacao": "ABC"}""", "ck_inscricoes_no_calculo_resumo")]
    [InlineData("sentido = 'DESFAVORAVEL'", """{"tem_vaga": true}""", "ck_inscricoes_no_calculo_vaga")]
    [InlineData("true", "{}", "pk_inscricoes_no_calculo")]
    [InlineData("true", """{"calculo_id": "0193d7c0-0000-7000-8000-0000000039ff"}""", "fk_inscricoes_no_calculo_calculo")]
    [InlineData("true", """{"inscricao_id": "0193d7c0-0000-7000-8000-0000000039ff"}""", "fk_inscricoes_no_calculo_inscricao")]
    public Task Inserir_Inscricoes_RecusaPeloNomeDaRestricao(string linha, string mudancas, string restricao) =>
        ExigirRecusaAsync("inscricoes_no_calculo", linha, mudancas, restricao);

    [Theory(DisplayName = "O banco recusa a vaga ocupada cuja modalidade, a da vaga ou a utilizada, não é da oferta no mesmo cálculo")]
    [InlineData("FORA_DA_OFERTA", "AC", "fk_classificados_nas_vagas_vaga")]
    [InlineData("AC", "FORA_DA_OFERTA", "fk_classificados_nas_vagas_utilizada")]
    public async Task Inserir_VagaComModalidadeForaDaOferta_RecusaPeloNomeDaRestricao(string daVaga, string utilizada, string restricao)
    {
        await using NpgsqlConnection conexao = await fixture.AbrirConexaoAsync();
        await using NpgsqlCommand comando = new("""
            INSERT INTO selecao.classificados_nas_vagas
                (calculo_id, inscricao_id, oferta_curso_origem_id, modalidade_da_vaga, modalidade_utilizada, ordem_do_preenchimento)
            SELECT calculo_id, inscricao_id, oferta_curso_origem_id, @da_vaga, @utilizada, 99
            FROM selecao.participacoes_na_classificacao AS participacao
            WHERE situacao = 'CLASSIFICAVEL' AND NOT EXISTS (
                SELECT 1 FROM selecao.classificados_nas_vagas AS ocupada
                WHERE ocupada.calculo_id = participacao.calculo_id AND ocupada.inscricao_id = participacao.inscricao_id)
            """, conexao);
        comando.Parameters.AddWithValue("da_vaga", daVaga);
        comando.Parameters.AddWithValue("utilizada", utilizada);

        await ExigirRecusaAsync(comando, restricao);
    }

    [Theory(DisplayName = "Outra tabela pode apontar para o cálculo com o processo, o item e o ciclo, e o banco recusa os de outro cálculo")]
    [InlineData("processo_seletivo_id", "id, processo_seletivo_id", "gen_random_uuid()")]
    [InlineData("ciclo_do_item", "id, processo_seletivo_id, item_do_edital, ciclo_do_item", "ciclo_do_item + 1")]
    [InlineData("item_do_edital", "id, processo_seletivo_id, item_do_edital, ciclo_do_item", "'outro-item'")]
    public async Task ChaveAlternativa_UsadaComoChaveEstrangeira_RecusaDadoDeOutroCalculo(string coluna, string chave, string outroValor)
    {
        await using NpgsqlConnection conexao = await fixture.AbrirConexaoAsync();
        await using NpgsqlTransaction transacao = await conexao.BeginTransactionAsync();
        await ExecutarAsync(conexao, $"CREATE TABLE selecao.prova_da_chave AS SELECT {chave} FROM selecao.calculos_da_classificacao");
        await ExecutarAsync(conexao,
            $"ALTER TABLE selecao.prova_da_chave ADD CONSTRAINT fk_prova FOREIGN KEY ({chave}) REFERENCES selecao.calculos_da_classificacao ({chave})");

        PostgresException erro = (await FluentActions.Awaiting(() => ExecutarAsync(conexao, $"UPDATE selecao.prova_da_chave SET {coluna} = {outroValor}"))
            .Should().ThrowAsync<PostgresException>()).Which;

        erro.ConstraintName.Should().Be("fk_prova");
    }

    private async Task ExigirRecusaAsync(string tabela, string linha, string mudancas, string restricao)
    {
        await using NpgsqlConnection conexao = await fixture.AbrirConexaoAsync();
        await using NpgsqlCommand comando = new($"""
            INSERT INTO selecao.{tabela}
            SELECT (jsonb_populate_record(gravada, @mudancas)).* FROM selecao.{tabela} AS gravada WHERE {linha} LIMIT 1
            """, conexao);
        comando.Parameters.AddWithValue("mudancas", NpgsqlDbType.Jsonb, mudancas);

        await ExigirRecusaAsync(comando, restricao);
    }

    private static async Task ExigirRecusaAsync(NpgsqlCommand comando, string restricao) =>
        (await FluentActions.Awaiting(() => comando.ExecuteNonQueryAsync()).Should().ThrowAsync<PostgresException>())
            .Which.ConstraintName.Should().Be(restricao);

    private static async Task ExecutarAsync(NpgsqlConnection conexao, string sql)
    {
        await using NpgsqlCommand comando = new(sql, conexao);
        await comando.ExecuteNonQueryAsync();
    }
}
