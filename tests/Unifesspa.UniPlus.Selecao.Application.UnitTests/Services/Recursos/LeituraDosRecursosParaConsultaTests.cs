namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class LeituraDosRecursosParaConsultaTests
{
    [Fact(DisplayName = "A consulta preserva as bancas quando não identifica a análise")]
    public async Task LerParaConsultaAsync_AnaliseNaoIdentificada_PreservaBancasSemAptidao()
    {
        CenarioDoRecursoDeUmaChamada apoio = new();
        BancaDaEtapa primeira = BancasDaChamadaDeTeste.Banca("avaliadora_primeira", TipoDeBanca.AnaliseDocumental);
        BancaDaEtapa outra = BancasDaChamadaDeTeste.Banca("avaliadora_outra", TipoDeBanca.AnaliseDocumental);
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(1, null, primeira, outra);
        apoio.Convocar(apoio.Chamada, apoio.Habilitacao.PublicarCom(etapa,
            new Dictionary<string, string[]?> { ["avaliadora_primeira"] = ["LB_PPI"], ["avaliadora_outra"] = null }));
        JulgamentoDeRecurso julgamento = apoio.ComRecurso(etapa.Id, TipoMotivoDeDecisao.AnaliseDocumental);
        RecursoDeChamadaParaAUnidade lido = (await Distribuicao(apoio).LerParaConsultaAsync(apoio.Processo, [julgamento], CancellationToken.None))[julgamento];
        ConferirAnaliseNaoIdentificada(lido, primeira.Id);
    }

    private static void ConferirAnaliseNaoIdentificada(RecursoDeChamadaParaAUnidade lido, Guid bancaId)
    {
        lido.Decisao.Situacao.Should().Be(SituacaoDoEncaminhamentoDaChamada.AnaliseNaoIdentificada);
        lido.Bancas.Should().NotBeNull();
        lido.Bancas!.GrupoDeVagasDaConvocacao.Should().NotBeNull();
        lido.Aptidao.Should().BeNull();
        OpcoesDoRecursoSemBanca.DaChamada(lido, new HashSet<Guid>()).PodeIndicar.Should().BeFalse();
        ConferenciaDoEncaminhamentoPelaUnidade.Indicar(lido, bancaId, new HashSet<Guid>()).IsFailure.Should().BeTrue();
    }

    [Fact(DisplayName = "A consulta lê modos e aptidão uma vez, sem travar ou somar as escolhas")]
    public async Task LerParaConsultaAsync_RecursosIguais_UsaMesmaCargaSemTravar()
    {
        CenarioDoRecursoDeUmaChamada apoio = new();
        EditalComTodosOsRecursosDeTeste edital = new();
        apoio.Convocar(apoio.Chamada, edital.Publicar(apoio.Habilitacao));
        PrepararAvaliacao(apoio, edital);
        JulgamentoDeRecurso primeiro = apoio.ComRecurso(edital.Heteroidentificacao.Id, TipoMotivoDeDecisao.Heteroidentificacao);
        JulgamentoDeRecurso segundo = apoio.ComRecurso(edital.Heteroidentificacao.Id, TipoMotivoDeDecisao.Heteroidentificacao);
        Dictionary<JulgamentoDeRecurso, RecursoDeChamadaParaAUnidade> lidos = await Distribuicao(apoio)
            .LerParaConsultaAsync(apoio.Processo, [primeiro, segundo], CancellationToken.None);
        lidos[primeiro].Decisao.Situacao.Should().Be(SituacaoDoEncaminhamentoDaChamada.Escolhida);
        lidos[primeiro].Decisao.Banca.Should().Be(edital.Recursos[0].Id);
        lidos[segundo].Decisao.Banca.Should().Be(lidos[primeiro].Decisao.Banca);
        await ConferirLeiturasAsync(apoio);
    }

    private static DistribuicaoDoRecursoDeChamada Distribuicao(CenarioDoRecursoDeUmaChamada apoio)
    {
        ConfiguracaoVigenteDoProcesso vigente = new(apoio.Cenario.Processos, apoio.Cenario.LeitorDaChamada);
        BancasDoRecursoDaChamada bancas = new(apoio.Cenario.Convocacoes, vigente);
        return new(bancas, apoio.Cenario.Formas, apoio.Cenario.Aptidao);
    }

    private static void PrepararAvaliacao(CenarioDoRecursoDeUmaChamada apoio, EditalComTodosOsRecursosDeTeste edital)
    {
        Guid avaliacao = Guid.CreateVersion7();
        BancaDeTeste banca = new(edital.Hetero[0].Id);
        DesignacaoNaBanca pessoa = banca.Titular("pessoa_avaliadora", FuncaoNaBanca.Presidencia);
        apoio.Cenario.Avaliacoes.ListarDasInscricoesAsync(default!, default!, default).ReturnsForAnyArgs(
            [new AvaliacaoNaAnalise(Guid.CreateVersion7(), edital.Hetero[0].Id, avaliacao, null, apoio.Inscricao)]);
        apoio.Cenario.Avaliacoes.ListarQuemAvaliouAsync(default!, default).ReturnsForAnyArgs(
            new[] { (Id: avaliacao, Pessoa: pessoa.Pessoa) }.ToLookup(static item => item.Id, static item => item.Pessoa));
    }

    private static async Task ConferirLeiturasAsync(CenarioDoRecursoDeUmaChamada apoio)
    {
        await apoio.Cenario.Formas.Received(1).ObterEmVigorAsync(apoio.Processo, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        await apoio.Cenario.Formas.DidNotReceiveWithAnyArgs().TravarAsync(default, default, default);
        await apoio.Cenario.Julgamentos.Received(1).ContarSemDecisaoPorBancaAsync(apoio.Processo, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        await apoio.Cenario.Cadastros.Received(1).ListarEncerradasAsync(apoio.Processo, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
    }
}
