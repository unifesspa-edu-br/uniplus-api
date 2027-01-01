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
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class QuemFaltouASessaoTests
{
    private readonly IAvaliacoesDaConvocacaoRepository _avaliacoes = Substitute.For<IAvaliacoesDaConvocacaoRepository>();
    private readonly IResultadosDasAvaliacoesRepository _resultados = Substitute.For<IResultadosDasAvaliacoesRepository>();
    private readonly IConvocacaoReader _convocacoes = Substitute.For<IConvocacaoReader>();
    private readonly IAgendaDasBancasRepository _agenda = Substitute.For<IAgendaDasBancasRepository>();
    private readonly Guid _primeira = Guid.NewGuid();
    private readonly Guid _segunda = Guid.NewGuid();
    private readonly PessoaDaBanca _pessoa = new("emissor", "pessoa-ficticia");
    private readonly DecisaoAConferir _decisao;
    private readonly Guid _banca;

    public QuemFaltouASessaoTests()
    {
        HabilitacaoComRecursoDeTeste habilitacao = new();
        ConfiguracaoPublicada configuracao = habilitacao.Publicar();
        _banca = configuracao.Avaliacao.Etapas.Single(etapa => etapa.Id == habilitacao.Documental).Bancas.First().Id;
        DecisaoContestada contestada = DecisaoContestada.Criar(LugarDaDecisao.DaEtapa(habilitacao.Documental),
            TipoMotivoDeDecisao.AnaliseDocumental, alvo: null, Guid.NewGuid());
        JulgamentoDeRecurso julgamento = JulgamentoDeRecurso.Abrir(Guid.NewGuid(), Guid.NewGuid(), contestada, CenarioDaBancaQueJulga.FimDoPrazo);
        _decisao = new(julgamento, Guid.NewGuid(), configuracao);
        RegistrarAvaliacoes(_decisao, _primeira, _segunda);
        RegistrarPessoas([]);
        RegistrarFaltas();
    }

    [Fact]
    public async Task ObterAsync_SomenteFaltas_Conhecido()
    {
        RegistrarFaltas(_primeira, _segunda);
        (await ObterAsync()).EhConhecido.Should().BeTrue();
    }

    [Fact]
    public async Task ObterAsync_FaltaEPessoaRegistrada_Conhecido()
    {
        RegistrarFaltas(_primeira);
        RegistrarPessoas([(_segunda, _pessoa)]);
        (await ObterAsync()).EhConhecido.Should().BeTrue();
        await _agenda.Received(1).ListarFaltasVigentesAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1 && ids.Contains(_primeira)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ObterAsync_FaltaEOutraSemRegistro_Incompleto()
    {
        RegistrarFaltas(_primeira);
        (await ObterAsync()).EhConhecido.Should().BeFalse();
    }

    [Fact]
    public async Task ObterAsync_TodasComPessoa_NaoConsultaFalta()
    {
        RegistrarPessoas([(_primeira, _pessoa), (_segunda, _pessoa)]);
        (await ObterAsync()).EhConhecido.Should().BeTrue();
        await _agenda.DidNotReceiveWithAnyArgs().ListarFaltasVigentesAsync(default!, default);
    }

    [Fact]
    public async Task UltimoParecerAsync_TodasComFalta_SemParecer()
    {
        RegistrarFaltas(_primeira, _segunda);
        (await ParecerAsync()).Should().Be(ParecerDaDecisaoContestada.SemParecer);
    }

    [Fact]
    public async Task Consultas_AvaliacaoDevolvidaComPessoaEFalta_PreservaPessoaESemParecer()
    {
        RegistrarPessoas([(_segunda, _pessoa)]);
        _agenda.ListarFaltasVigentesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(chamada => chamada.Arg<IReadOnlyCollection<Guid>>()
                .Select(id => new FaltaVigente(id, Guid.NewGuid(), null)).ToArray());
        (await ParecerAsync()).Should().Be(ParecerDaDecisaoContestada.SemParecer);
        QuemAvaliou resultado = await ObterAsync();
        resultado.EhConhecido.Should().BeTrue();
        resultado.Inclui(_pessoa).Should().BeTrue();
        await _agenda.Received(1).ListarFaltasVigentesAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1 && ids.Contains(_primeira)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UltimoParecerAsync_FaltaEmParteDasAvaliacoes_Desconhecido()
    {
        RegistrarFaltas(_primeira);
        (await ParecerAsync()).Should().Be(ParecerDaDecisaoContestada.Desconhecido);
    }

    [Fact]
    public async Task UltimoParecerAsync_ComParecer_ConhecidoENaoConsultaFalta()
    {
        UltimoParecer parecer = new(Guid.NewGuid(), _primeira, Guid.NewGuid(), Guid.NewGuid(), CenarioDaBancaQueJulga.FimDoPrazo);
        _avaliacoes.ObterUltimoRegistradoAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(parecer);
        (await ParecerAsync()).Should().Be(ParecerDaDecisaoContestada.Conhecido(parecer));
        await _agenda.DidNotReceiveWithAnyArgs().ListarFaltasVigentesAsync(default!, default);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Consultas_VariasDecisoes_UmaLeituraDeFaltas(bool consultarParecer)
    {
        DecisaoAConferir outra = OutraDecisao();
        RegistrarAvaliacoesDeDuasDecisoes(outra);
        RegistrarFaltas(_primeira, _segunda);
        if (consultarParecer) { await Consulta().UltimoParecerAsync([_decisao, outra], CancellationToken.None); }
        else { await Consulta().ObterAsync([_decisao, outra], CancellationToken.None); }
        await _agenda.Received(1).ListarFaltasVigentesAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 2 && ids.Contains(_primeira) && ids.Contains(_segunda)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UltimoParecerAsync_ParecerEmUmaDecisaoEOutraComFalta_PreservaOsDoisResultados()
    {
        DecisaoAConferir outra = OutraDecisao();
        RegistrarAvaliacoesDeDuasDecisoes(outra);
        RegistrarFaltas(_segunda);
        UltimoParecer parecer = new(Guid.NewGuid(), _primeira, Guid.NewGuid(), Guid.NewGuid(), CenarioDaBancaQueJulga.FimDoPrazo);
        _avaliacoes.ObterUltimoRegistradoAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(_primeira)), Arg.Any<CancellationToken>())
            .Returns(parecer);
        IReadOnlyDictionary<Guid, ParecerDaDecisaoContestada> resultado = await Consulta().UltimoParecerAsync([_decisao, outra], CancellationToken.None);
        resultado[_decisao.Julgamento.Id].Should().Be(ParecerDaDecisaoContestada.Conhecido(parecer));
        resultado[outra.Julgamento.Id].Should().Be(ParecerDaDecisaoContestada.SemParecer);
        await _agenda.Received(1).ListarFaltasVigentesAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1 && ids.Contains(_segunda)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegistrarPropostaAsync_FaltaRegistrada_BancaJulga()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaChamada();
        cenario.Avaliaram();
        cenario.Agenda.ListarFaltasVigentesAsync(default!, default)
            .ReturnsForAnyArgs(chamada => chamada.Arg<IReadOnlyCollection<Guid>>()
                .Select(id => new FaltaVigente(id, Guid.NewGuid(), null)).ToArray());
        (await cenario.RegistrarPropostaAsync()).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task RegistrarPropostaAsync_SemFaltaRegistradaNemAvaliador_BancaNaoJulga()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaChamada();
        cenario.Avaliaram();
        (await cenario.RegistrarPropostaAsync()).Errors.Should().ContainSingle()
            .Which.Error.Code.Should().Be(JulgamentoDeRecursoErrorCodes.DeliberacaoNaoSuportada);
    }

    [Fact]
    public async Task RegistrarPropostaAsync_PessoaRegistradaComFalta_BancaContinuaImpedida()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaChamada();
        cenario.Avaliaram(cenario.Integrante.Pessoa);
        cenario.Agenda.ListarFaltasVigentesAsync(default!, default)
            .ReturnsForAnyArgs(chamada => chamada.Arg<IReadOnlyCollection<Guid>>()
                .Select(id => new FaltaVigente(id, Guid.NewGuid(), null)).ToArray());
        (await cenario.RegistrarPropostaAsync()).Errors.Should().ContainSingle()
            .Which.Error.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
    }

    [Fact]
    public async Task RegistrarPropostaAsync_FaltaEPessoaRegistradaEmOutraAvaliacao_BancaContinuaImpedida()
    {
        CenarioDaBancaQueJulga cenario = CenarioDaBancaQueJulga.DeUmaChamada();
        cenario.AnalisesDaChamada((cenario.Julgamento.InscricaoId, []), (cenario.Julgamento.InscricaoId, [cenario.Integrante.Pessoa]));
        cenario.Agenda.ListarFaltasVigentesAsync(default!, default)
            .ReturnsForAnyArgs(chamada => chamada.Arg<IReadOnlyCollection<Guid>>()
                .Select(id => new FaltaVigente(id, Guid.NewGuid(), null)).ToArray());
        (await cenario.RegistrarPropostaAsync()).Errors.Should().ContainSingle()
            .Which.Error.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
    }

    private QuemAvaliouAPessoa Consulta() => new(_avaliacoes, _resultados, _convocacoes, _agenda);

    private async Task<QuemAvaliou> ObterAsync() =>
        (await Consulta().ObterAsync([_decisao], CancellationToken.None))[_decisao.Julgamento.Id];

    private async Task<ParecerDaDecisaoContestada> ParecerAsync() =>
        (await Consulta().UltimoParecerAsync([_decisao], CancellationToken.None))[_decisao.Julgamento.Id];

    private void RegistrarPessoas((Guid Id, PessoaDaBanca Pessoa)[] pessoas) =>
        _avaliacoes.ListarQuemAvaliouAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(pessoas.ToLookup(static par => par.Id, static par => par.Pessoa));

    private void RegistrarFaltas(params Guid[] ids) =>
        _agenda.ListarFaltasVigentesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(ids.Select(id => new FaltaVigente(id, Guid.NewGuid(), null)).ToArray());

    private void RegistrarAvaliacoes(DecisaoAConferir decisao, params Guid[] ids) =>
        _avaliacoes.ListarDasInscricoesAsync(Arg.Any<ChamadaAvaliada>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(ids.Select(id => Avaliacao(decisao, id)).ToArray());

    private AvaliacaoNaAnalise Avaliacao(DecisaoAConferir decisao, Guid id) =>
        new(Guid.NewGuid(), _banca, id, null, decisao.Julgamento.InscricaoId);

    private DecisaoAConferir OutraDecisao()
    {
        JulgamentoDeRecurso julgamento = JulgamentoDeRecurso.Abrir(_decisao.Julgamento.ProcessoSeletivoId, Guid.NewGuid(),
            _decisao.Julgamento.Contestada, CenarioDaBancaQueJulga.FimDoPrazo);
        return new(julgamento, _decisao.VersaoRegenteId, _decisao.Configuracao);
    }

    private void RegistrarAvaliacoesDeDuasDecisoes(DecisaoAConferir outra) =>
        _avaliacoes.ListarDasInscricoesAsync(Arg.Any<ChamadaAvaliada>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([Avaliacao(_decisao, _primeira), Avaliacao(outra, _segunda)]);
}
