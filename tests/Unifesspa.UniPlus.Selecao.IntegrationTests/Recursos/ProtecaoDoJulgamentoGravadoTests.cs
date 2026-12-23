namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

/// <summary>O banco só aceita incluir linhas do julgamento, cada uma ligada às do mesmo julgamento e do mesmo processo.</summary>
[Trait("Category", "Integration")]
public sealed class ProtecaoDoJulgamentoGravadoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    public static TheoryData<string> Tabelas => [.. LinhasDoJulgamento.Tabelas];

    [Theory(DisplayName = "Nenhuma linha do julgamento é alterada, apagada ou esvaziada")]
    [MemberData(nameof(Tabelas))]
    public async Task Gravado_NaoMuda(string tabela)
    {
        CenarioDoJulgamentoGravado cenario = await CenarioDoJulgamentoGravado.CriarAsync(fixture);

        foreach (string comando in new[] { $"UPDATE selecao.{tabela} SET id = id", $"DELETE FROM selecao.{tabela}", $"TRUNCATE selecao.{tabela} CASCADE" })
        {
            PostgresException erro = await cenario.RecusaAsync(comando);
            erro.SqlState.Should().Be("23514", comando);
            erro.MessageText.Should().Be($"A tabela {tabela} é protegida contra esta operação.", comando);
        }
    }

    [Theory(DisplayName = "A linha bem formada é aceita, de modo que cada recusa se deve só à coluna mudada")]
    [MemberData(nameof(Tabelas))]
    public async Task LinhaBemFormada_Aceita(string tabela)
    {
        CenarioDoJulgamentoGravado cenario = await CenarioDoJulgamentoGravado.CriarAsync(fixture);

        Func<Task> incluir = () => cenario.IncluirAsync(tabela);

        await incluir.Should().NotThrowAsync();
    }

    [Theory(DisplayName = "O que o julgamento só admite uma vez não se repete")]
    [InlineData("julgamentos_de_recurso", "anterior_id=NULL", "ux_julgamentos_de_recurso_decisao")]
    [InlineData("julgamentos_de_recurso", "anterior_id={julgamento}", "ux_julgamentos_de_recurso_anterior")]
    [InlineData("recursos_do_julgamento", "decisao_recorrida_id={decisaoRecorrida}", "ux_recursos_do_julgamento_decisao")]
    [InlineData("encaminhamentos_do_recurso", "numero=1", "ux_encaminhamentos_do_recurso_numero")]
    [InlineData("propostas_do_julgamento", "numero=1", "ux_propostas_do_julgamento_numero")]
    [InlineData("votos_do_julgamento", "numero_no_lugar=1", "ux_votos_do_julgamento_lugar")]
    [InlineData("notas_da_proposta", "area_codigo='MATEMATICA'", "ux_notas_da_proposta_edicao_area")]
    [InlineData("votacoes_do_julgamento", "proposta_id={proposta}", "ux_votacoes_do_julgamento_proposta")]
    [InlineData("devolucoes_da_proposta", "proposta_id={propostaDevolvida}", "ux_devolucoes_da_proposta_proposta")]
    [InlineData("decisoes_de_recurso", "julgamento_id={julgamento}; proposta_id={proposta}", "ux_decisoes_de_recurso_julgamento")]
    public async Task Repetido_Recusado(string tabela, string alteracoes, string chave)
    {
        CenarioDoJulgamentoGravado cenario = await CenarioDoJulgamentoGravado.CriarAsync(fixture);

        PostgresException erro = await cenario.RecusaDaInclusaoAsync(tabela, alteracoes);

        (erro.SqlState, erro.ConstraintName).Should().Be((PostgresErrorCodes.UniqueViolation, chave));
    }

    [Theory(DisplayName = "A mesma inscrição tem outro julgamento quando contesta outra decisão, outra parte dela ou outra chamada")]
    [InlineData("anterior_id=NULL; tipo_de_decisao='HOMOLOGACAO_DAS_INSCRICOES'")]
    [InlineData("anterior_id=NULL; tipo_do_alvo='AREA_ENEM'; alvo='REDACAO'")]
    [InlineData("anterior_id=NULL; chamada_id=gen_random_uuid()")]
    [InlineData("anterior_id=NULL; tipo_fase_origem_id=NULL; etapa_processo_id=gen_random_uuid()")]
    public async Task OutraDecisaoContestada_AbreOutroJulgamento(string alteracoes)
    {
        CenarioDoJulgamentoGravado cenario = await CenarioDoJulgamentoGravado.CriarAsync(fixture);

        Func<Task> incluir = () => cenario.IncluirAsync("julgamentos_de_recurso", alteracoes);

        await incluir.Should().NotThrowAsync();
    }

    [Theory(DisplayName = "A linha não se liga a outro processo, a outra inscrição, a outro julgamento nem a outra proposta")]
    [InlineData("julgamentos_de_recurso", "anterior_id=NULL; chamada_id=gen_random_uuid(); inscricao_id={inscricaoDeOutroProcesso}", "fk_julgamentos_de_recurso_inscricao")]
    [InlineData("julgamentos_de_recurso", "anterior_id={seguinteDeOutroProcesso}", "fk_julgamentos_de_recurso_anterior")]
    [InlineData("recursos_do_julgamento", "julgamento_id={julgamentoDeOutroProcesso}", "fk_recursos_do_julgamento_julgamento")]
    [InlineData("recursos_do_julgamento", "decisao_recorrida_id=gen_random_uuid()", "fk_recursos_do_julgamento_decisao_recorrida")]
    [InlineData("encaminhamentos_do_recurso", "julgamento_id={julgamentoDeOutroProcesso}", "fk_encaminhamentos_do_recurso_julgamento")]
    [InlineData("encaminhamentos_do_recurso", "banca_id={bancaDeOutroProcesso}", "fk_encaminhamentos_do_recurso_banca")]
    [InlineData("encaminhamentos_do_recurso", "versao_configuracao_id={versaoDeOutroProcesso}", "fk_encaminhamentos_do_recurso_versao")]
    [InlineData("propostas_do_julgamento", "encaminhamento_id={encaminhamentoDoSeguinte}", "fk_propostas_do_julgamento_encaminhamento")]
    [InlineData("votos_do_julgamento", "proposta_id=gen_random_uuid()", "fk_votos_do_julgamento_proposta")]
    [InlineData("notas_da_proposta", "proposta_id=gen_random_uuid()", "fk_notas_da_proposta_proposta")]
    [InlineData("votos_do_julgamento", "lugar_id=gen_random_uuid()", "fk_votos_do_julgamento_lugar")]
    [InlineData("votos_do_julgamento", "designacao_de_quem_votou_id=gen_random_uuid()", "fk_votos_do_julgamento_designacao")]
    [InlineData("votacoes_do_julgamento", "proposta_id=gen_random_uuid()", "fk_votacoes_do_julgamento_proposta")]
    [InlineData("devolucoes_da_proposta", "proposta_id=gen_random_uuid()", "fk_devolucoes_da_proposta_proposta")]
    [InlineData("decisoes_de_recurso", "proposta_id={proposta}", "fk_decisoes_de_recurso_proposta")]
    [InlineData("decisoes_de_recurso", "votacao_id={votacao}", "fk_decisoes_de_recurso_votacao")]
    [InlineData("decisoes_de_recurso", "motivo_id=gen_random_uuid()", "fk_decisoes_de_recurso_motivo")]
    public async Task LigadaAOutroRegistro_Recusada(string tabela, string alteracoes, string chave)
    {
        CenarioDoJulgamentoGravado cenario = await CenarioDoJulgamentoGravado.CriarAsync(fixture);

        PostgresException erro = await cenario.RecusaDaInclusaoAsync(tabela, alteracoes);

        (erro.SqlState, erro.ConstraintName).Should().Be((PostgresErrorCodes.ForeignKeyViolation, chave));
    }
}
