namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

/// <summary>O banco recusa a linha do julgamento com valor impossível e a que não guarda o resultado cifrado.</summary>
[Trait("Category", "Integration")]
public sealed class RestricoesDoJulgamentoGravadoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    private const string SemCifra = "resultado_cifrado=NULL; resultado_hmac=NULL";

    [Theory(DisplayName = "O valor impossível é recusado")]
    [InlineData("julgamentos_de_recurso", "tipo_fase_origem_id=NULL", "ck_julgamentos_de_recurso_lugar")]
    [InlineData("julgamentos_de_recurso", "etapa_processo_id=gen_random_uuid()", "ck_julgamentos_de_recurso_lugar")]
    [InlineData("julgamentos_de_recurso", "alvo='REDACAO'", "ck_julgamentos_de_recurso_alvo")]
    [InlineData("julgamentos_de_recurso", "id={seguinte}", "ck_julgamentos_de_recurso_anterior")]
    [InlineData("encaminhamentos_do_recurso", "numero=0", "ck_encaminhamentos_do_recurso_numero")]
    [InlineData("encaminhamentos_do_recurso", "indicado_por_conta_id=NULL", "ck_encaminhamentos_do_recurso_autoria")]
    [InlineData("encaminhamentos_do_recurso", "indicado_por_emissor=NULL", "ck_encaminhamentos_do_recurso_autoria")]
    [InlineData("propostas_do_julgamento", "numero=0", "ck_propostas_do_julgamento_numero")]
    [InlineData("votos_do_julgamento", "numero_no_lugar=0", "ck_votos_do_julgamento_numero")]
    [InlineData("votos_do_julgamento", "funcao_do_voto='OUTRA'", "ck_votos_do_julgamento_funcao")]
    [InlineData("votacoes_do_julgamento", "ausentes=-1", "ck_votacoes_do_julgamento_ausentes")]
    [InlineData("votacoes_do_julgamento", "encerrada_por_conta_id=NULL", "ck_votacoes_do_julgamento_autoria")]
    [InlineData("devolucoes_da_proposta", "justificativa_cifrada=''::bytea", "ck_devolucoes_da_proposta_justificativa")]
    [InlineData("devolucoes_da_proposta", "justificativa_cifrada=decode(repeat('00', 10801), 'hex')", "ck_devolucoes_da_proposta_justificativa")]
    [InlineData("decisoes_de_recurso", "justificativa_cifrada=''::bytea", "ck_decisoes_de_recurso_justificativa")]
    [InlineData("decisoes_de_recurso", "justificativa_cifrada=decode(repeat('00', 10801), 'hex')", "ck_decisoes_de_recurso_justificativa")]
    public async Task ValorImpossivel_Recusado(string tabela, string alteracoes, string regra) =>
        await ConferirRecusaAsync(tabela, alteracoes, regra);

    [Theory(DisplayName = "O resultado sem o conteúdo cifrado ou sem o HMAC é recusado")]
    [InlineData("propostas_do_julgamento", "resultado_cifrado=NULL")]
    [InlineData("propostas_do_julgamento", "resultado_hmac=NULL")]
    [InlineData("votacoes_do_julgamento", "resultado_cifrado=NULL")]
    [InlineData("votacoes_do_julgamento", "resultado_hmac=NULL")]
    [InlineData("decisoes_de_recurso", "resultado_cifrado=NULL")]
    [InlineData("decisoes_de_recurso", "resultado_hmac=NULL")]
    public async Task ColunaCifradaVazia_Recusada(string tabela, string alteracoes)
    {
        CenarioDoJulgamentoGravado cenario = await CenarioDoJulgamentoGravado.CriarAsync(fixture);

        PostgresException erro = await cenario.RecusaDaInclusaoAsync(tabela, alteracoes);

        erro.SqlState.Should().Be(PostgresErrorCodes.NotNullViolation);
        alteracoes.Should().StartWith(erro.ColumnName);
    }

    [Theory(DisplayName = "O voto sem o resultado, e o de quem deixou o lugar com ele, são recusados")]
    [InlineData(SemCifra)]
    [InlineData("resultado_cifrado=NULL")]
    [InlineData("resultado_hmac=NULL")]
    [InlineData("deixou_o_lugar=true")]
    [InlineData("deixou_o_lugar=true; resultado_cifrado=NULL")]
    public async Task VotoComResultadoIndevido_Recusado(string alteracoes) =>
        await ConferirRecusaAsync("votos_do_julgamento", alteracoes, "ck_votos_do_julgamento_resultado");

    [Theory(DisplayName = "O voto de quem deixou o lugar, a votação encerrada pelo último voto e a maior justificativa são aceitos")]
    [InlineData("votos_do_julgamento", "deixou_o_lugar=true; " + SemCifra)]
    [InlineData("votacoes_do_julgamento", "encerrada_por_emissor=NULL; encerrada_por_conta_id=NULL")]
    [InlineData("encaminhamentos_do_recurso", "indicado_por_emissor=NULL; indicado_por_conta_id=NULL")]
    [InlineData("encaminhamentos_do_recurso", "indicado_por_emissor='emissor'; indicado_por_conta_id='conta'")]
    [InlineData("decisoes_de_recurso", "justificativa_cifrada=decode(repeat('00', 10800), 'hex')")]
    public async Task FormaPermitida_Aceita(string tabela, string alteracoes)
    {
        CenarioDoJulgamentoGravado cenario = await CenarioDoJulgamentoGravado.CriarAsync(fixture);

        Func<Task> incluir = () => cenario.IncluirAsync(tabela, alteracoes);

        await incluir.Should().NotThrowAsync();
    }

    private async Task ConferirRecusaAsync(string tabela, string alteracoes, string regra)
    {
        CenarioDoJulgamentoGravado cenario = await CenarioDoJulgamentoGravado.CriarAsync(fixture);

        PostgresException erro = await cenario.RecusaDaInclusaoAsync(tabela, alteracoes);

        (erro.SqlState, erro.ConstraintName).Should().Be((PostgresErrorCodes.CheckViolation, regra));
    }
}
