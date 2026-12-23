namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

/// <summary>O banco recusa a linha do julgamento com valor impossível e a que não guarda o resultado em exatamente uma forma.</summary>
[Trait("Category", "Integration")]
public sealed class RestricoesDoJulgamentoGravadoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    private const string Cifra = "resultado_cifrado=decode('01', 'hex'); resultado_hmac=decode('02', 'hex')";
    private const string CifraSemHmac = "resultado_cifrado=decode('01', 'hex')";
    private const string HmacSemCifra = "resultado_hmac=decode('02', 'hex')";
    private const string PropostaSemClaro = "item_melhora=NULL";
    private const string VotoSemClaro = "sentido=NULL";
    private const string VotacaoSemClaro = "sentido_apurado=NULL; favoraveis=NULL; desfavoraveis=NULL";
    private const string DecisaoSemClaro = "sentido=NULL; motivo_id=NULL";

    [Theory(DisplayName = "O valor impossível é recusado")]
    [InlineData("julgamentos_de_recurso", "tipo_fase_origem_id=NULL", "ck_julgamentos_de_recurso_lugar")]
    [InlineData("julgamentos_de_recurso", "etapa_processo_id=gen_random_uuid()", "ck_julgamentos_de_recurso_lugar")]
    [InlineData("julgamentos_de_recurso", "alvo='REDACAO'", "ck_julgamentos_de_recurso_alvo")]
    [InlineData("julgamentos_de_recurso", "id={seguinte}", "ck_julgamentos_de_recurso_anterior")]
    [InlineData("encaminhamentos_do_recurso", "numero=0", "ck_encaminhamentos_do_recurso_numero")]
    [InlineData("propostas_do_julgamento", "numero=0", "ck_propostas_do_julgamento_numero")]
    [InlineData("notas_da_proposta", "edicao_codigo=''", "ck_notas_da_proposta_edicao")]
    [InlineData("notas_da_proposta", "area_codigo='FILOSOFIA'", "ck_notas_da_proposta_area")]
    [InlineData("notas_da_proposta", "nota=1000.001", "ck_notas_da_proposta_nota")]
    [InlineData("notas_da_proposta", "nota=-0.001", "ck_notas_da_proposta_nota")]
    [InlineData("notas_da_proposta", "situacao='OUTRA'", "ck_notas_da_proposta_situacao")]
    [InlineData("notas_da_proposta", "situacao='AUSENTE'", "ck_notas_da_proposta_ausente")]
    [InlineData("votos_do_julgamento", "numero_no_lugar=0", "ck_votos_do_julgamento_numero")]
    [InlineData("votos_do_julgamento", "funcao_do_voto='OUTRA'", "ck_votos_do_julgamento_funcao")]
    [InlineData("votos_do_julgamento", "sentido='OUTRO'", "ck_votos_do_julgamento_sentido")]
    [InlineData("votacoes_do_julgamento", "favoraveis=-1", "ck_votacoes_do_julgamento_contagem")]
    [InlineData("votacoes_do_julgamento", "desfavoraveis=-1", "ck_votacoes_do_julgamento_contagem")]
    [InlineData("votacoes_do_julgamento", "ausentes=-1", "ck_votacoes_do_julgamento_ausentes")]
    [InlineData("votacoes_do_julgamento", "sentido_apurado='OUTRO'", "ck_votacoes_do_julgamento_sentido")]
    [InlineData("votacoes_do_julgamento", "encerrada_por_conta_id=NULL", "ck_votacoes_do_julgamento_autoria")]
    [InlineData("devolucoes_da_proposta", "justificativa_cifrada=''::bytea", "ck_devolucoes_da_proposta_justificativa")]
    [InlineData("devolucoes_da_proposta", "justificativa_cifrada=decode(repeat('00', 10801), 'hex')", "ck_devolucoes_da_proposta_justificativa")]
    [InlineData("decisoes_de_recurso", "sentido='OUTRO'", "ck_decisoes_de_recurso_sentido")]
    [InlineData("decisoes_de_recurso", "justificativa_cifrada=''::bytea", "ck_decisoes_de_recurso_justificativa")]
    [InlineData("decisoes_de_recurso", "justificativa_cifrada=decode(repeat('00', 10801), 'hex')", "ck_decisoes_de_recurso_justificativa")]
    public async Task ValorImpossivel_Recusado(string tabela, string alteracoes, string regra) =>
        await ConferirRecusaAsync(tabela, alteracoes, regra);

    [Theory(DisplayName = "O resultado sem nenhuma forma, nas duas ou incompleto é recusado")]
    [InlineData("propostas_do_julgamento", PropostaSemClaro)]
    [InlineData("propostas_do_julgamento", Cifra)]
    [InlineData("propostas_do_julgamento", PropostaSemClaro + ";" + CifraSemHmac)]
    [InlineData("propostas_do_julgamento", HmacSemCifra)]
    [InlineData("votos_do_julgamento", VotoSemClaro)]
    [InlineData("votos_do_julgamento", Cifra)]
    [InlineData("votos_do_julgamento", VotoSemClaro + ";" + CifraSemHmac)]
    [InlineData("votos_do_julgamento", HmacSemCifra)]
    [InlineData("votos_do_julgamento", "deixou_o_lugar=true")]
    [InlineData("votos_do_julgamento", "deixou_o_lugar=true; " + VotoSemClaro + ";" + Cifra)]
    [InlineData("votacoes_do_julgamento", VotacaoSemClaro)]
    [InlineData("votacoes_do_julgamento", "favoraveis=NULL")]
    [InlineData("votacoes_do_julgamento", Cifra)]
    [InlineData("votacoes_do_julgamento", "sentido_apurado=NULL; " + Cifra)]
    [InlineData("votacoes_do_julgamento", VotacaoSemClaro + ";" + CifraSemHmac)]
    [InlineData("votacoes_do_julgamento", HmacSemCifra)]
    [InlineData("decisoes_de_recurso", DecisaoSemClaro)]
    [InlineData("decisoes_de_recurso", "motivo_id=NULL")]
    [InlineData("decisoes_de_recurso", Cifra)]
    [InlineData("decisoes_de_recurso", "sentido=NULL; " + Cifra)]
    [InlineData("decisoes_de_recurso", DecisaoSemClaro + ";" + CifraSemHmac)]
    [InlineData("decisoes_de_recurso", HmacSemCifra)]
    public async Task ResultadoForaDeUmaSoForma_Recusado(string tabela, string alteracoes) =>
        await ConferirRecusaAsync(tabela, alteracoes, $"ck_{tabela}_resultado");

    [Theory(DisplayName = "O resultado só cifrado, o voto de quem deixou o lugar, a votação encerrada pelo último voto e os limites da nota são aceitos")]
    [InlineData("propostas_do_julgamento", PropostaSemClaro + ";" + Cifra)]
    [InlineData("notas_da_proposta", "situacao='AUSENTE'; nota=0")]
    [InlineData("notas_da_proposta", "nota=1000")]
    [InlineData("votos_do_julgamento", VotoSemClaro + ";" + Cifra)]
    [InlineData("votos_do_julgamento", "deixou_o_lugar=true; " + VotoSemClaro)]
    [InlineData("votacoes_do_julgamento", VotacaoSemClaro + ";" + Cifra)]
    [InlineData("votacoes_do_julgamento", "encerrada_por_emissor=NULL; encerrada_por_conta_id=NULL")]
    [InlineData("decisoes_de_recurso", DecisaoSemClaro + ";" + Cifra)]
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
