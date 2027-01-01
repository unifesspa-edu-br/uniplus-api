namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class UltimoParecerDaDecisaoTests
{
    private readonly IAvaliacoesDaConvocacaoRepository _avaliacoes = Substitute.For<IAvaliacoesDaConvocacaoRepository>();
    private readonly IResultadosDasAvaliacoesRepository _resultados = Substitute.For<IResultadosDasAvaliacoesRepository>();
    private readonly IConvocacaoReader _convocacoes = Substitute.For<IConvocacaoReader>();
    private readonly IAgendaDasBancasRepository _agenda = Substitute.For<IAgendaDasBancasRepository>();

    public UltimoParecerDaDecisaoTests() =>
        _agenda.ListarFaltasVigentesAsync(default!, default).ReturnsForAnyArgs(Array.Empty<FaltaVigente>());

    [Fact]
    public async Task UltimoParecerAsync_ComAvaliacaoEParecer_Conhecido()
    {
        (DecisaoAConferir decisao, Guid avaliacaoId) = DecisaoComAvaliacao();
        UltimoParecer parecer = new(Guid.NewGuid(), avaliacaoId, Guid.NewGuid(), Guid.NewGuid(), CenarioDaBancaQueJulga.FimDoPrazo);
        _avaliacoes.ObterUltimoRegistradoAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(parecer);

        ParecerDaDecisaoContestada resultado = await ConsultarAsync(decisao);

        resultado.Should().Be(ParecerDaDecisaoContestada.Conhecido(parecer));
        await _avaliacoes.Received(1).ObterUltimoRegistradoAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1 && ids.Contains(avaliacaoId)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UltimoParecerAsync_ComAvaliacaoSemParecer_Desconhecido()
    {
        (DecisaoAConferir decisao, _) = DecisaoComAvaliacao();

        (await ConsultarAsync(decisao)).Should().Be(ParecerDaDecisaoContestada.Desconhecido);
    }

    [Fact]
    public async Task UltimoParecerAsync_SemAvaliacaoESemEnvio_SemParecer()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaChamada();
        cenario.NaoConcluiuOEnvio();
        DecisaoAConferir decisao = Decisao(cenario);
        QuemAvaliouAPessoa consulta = new(cenario.Avaliacoes, cenario.Resultados, cenario.Convocacoes, cenario.Agenda);

        (await consulta.UltimoParecerAsync([decisao], CancellationToken.None))[decisao.Julgamento.Id]
            .Should().Be(ParecerDaDecisaoContestada.SemParecer);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UltimoParecerAsync_SemAvaliacaoEEnvioNaoComprovado_Desconhecido(bool deChamada)
    {
        CenarioDaBancaQueJulga cenario = deChamada ? CenarioDaBancaQueJulga.DeUmaChamada() : new();
        DecisaoAConferir decisao = Decisao(cenario);

        (await ConsultarAsync(decisao)).Should().Be(ParecerDaDecisaoContestada.Desconhecido);
    }

    private (DecisaoAConferir Decisao, Guid AvaliacaoId) DecisaoComAvaliacao()
    {
        HabilitacaoComRecursoDeTeste habilitacao = new();
        ConfiguracaoPublicada configuracao = habilitacao.Publicar(true, idDaBanca: CenarioDaBancaQueJulga.BancaId);
        DecisaoContestada contestada = DecisaoContestada.Criar(LugarDaDecisao.DaEtapa(habilitacao.Documental),
            TipoMotivoDeDecisao.AnaliseDocumental, alvo: null, Guid.NewGuid());
        JulgamentoDeRecurso julgamento = JulgamentoDeRecurso.Abrir(Guid.NewGuid(), Guid.NewGuid(), contestada, CenarioDaBancaQueJulga.FimDoPrazo);
        DecisaoAConferir decisao = new(julgamento, Guid.NewGuid(), configuracao);
        Guid avaliacaoId = Guid.NewGuid();
        Guid bancaId = configuracao.Avaliacao.Etapas.Single(etapa => etapa.Id == habilitacao.Documental).Bancas.Single().Id;
        _avaliacoes.ListarDasInscricoesAsync(Arg.Any<ChamadaAvaliada>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([new AvaliacaoNaAnalise(Guid.NewGuid(), bancaId, avaliacaoId, null, julgamento.InscricaoId)]);
        return (decisao, avaliacaoId);
    }

    private static DecisaoAConferir Decisao(CenarioDaBancaQueJulga cenario)
    {
        HabilitacaoComRecursoDeTeste habilitacao = new();
        return new(cenario.Julgamento, cenario.VersaoRegente.Id,
            habilitacao.Publicar(true, idDaBanca: CenarioDaBancaQueJulga.BancaId));
    }

    private async Task<ParecerDaDecisaoContestada> ConsultarAsync(DecisaoAConferir decisao)
    {
        QuemAvaliouAPessoa consulta = new(_avaliacoes, _resultados, _convocacoes, _agenda);
        return (await consulta.UltimoParecerAsync([decisao], CancellationToken.None))[decisao.Julgamento.Id];
    }
}
