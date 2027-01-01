namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AptidaoDasBancasDoRecursoTests
{
    private readonly HabilitacaoComRecursoDeTeste _habilitacao = new();
    private readonly ICadastroDaBancaRepository _cadastros = Substitute.For<ICadastroDaBancaRepository>();
    private readonly CenarioDaBancaQueJulga _cenario;
    private readonly ConfiguracaoPublicada _configuracao;
    private readonly BancaDeclarada _banca;
    private readonly Guid _avaliadora;

    public AptidaoDasBancasDoRecursoTests()
    {
        _configuracao = _habilitacao.Publicar(idDaBanca: CenarioDaBancaQueJulga.BancaId);
        _avaliadora = _configuracao.Avaliacao.Etapas.Single(etapa => etapa.Id == _habilitacao.Documental).Bancas.Single().Id;
        DecisaoContestada decisao = DecisaoContestada.Criar(LugarDaDecisao.DaEtapa(_habilitacao.Documental),
            TipoMotivoDeDecisao.AnaliseDocumental, alvo: null, Guid.CreateVersion7());
        _cenario = new(contestada: decisao);
        _banca = new(0, 1, TiposDeBancaCopiadosDeTeste.DeRecursos(), BancasDeTeste.Regra()) { Id = CenarioDaBancaQueJulga.BancaId };
        _cadastros.ListarEncerradasAsync(default, default!, default).ReturnsForAnyArgs(new HashSet<Guid>());
        _cenario.Julgamentos.ContarSemDecisaoPorBancaAsync(default, default!, default)
            .ReturnsForAnyArgs(new Dictionary<Guid, int>());
    }

    [Fact]
    public async Task LerAsync_BancaPronta_RetornaApta()
    {
        (await LerBancaAsync(_banca)).Apta.Should().BeTrue();
    }

    [Fact]
    public async Task LerAsync_BancaEncerrada_NaoEstaApta()
    {
        _cadastros.ListarEncerradasAsync(default, default!, default).ReturnsForAnyArgs(new HashSet<Guid> { _banca.Id });
        (await LerBancaAsync(_banca)).Apta.Should().BeFalse();
    }

    [Fact]
    public async Task LerAsync_ComposicaoIncompleta_NaoEstaApta()
    {
        _cenario.Composicoes.ObterDaBancaAsync(_banca.Id, Arg.Any<CancellationToken>())
            .Returns(new ComposicaoDaBanca(_banca.Id, [], []));
        (await LerBancaAsync(_banca)).ComposicaoPronta.Should().BeFalse();
    }

    [Fact]
    public async Task LerAsync_BancaAtendeCategorias_NaoEstaApta()
    {
        (await LerBancaAsync(_banca with { CandidatosAtendidos = ["RENDA"] })).ComposicaoPronta.Should().BeFalse();
    }

    [Fact]
    public async Task LerAsync_QuemAvaliouAtuaNaBanca_Impedida()
    {
        AvaliacaoCom(_cenario.Vice.Pessoa);
        (await LerBancaAsync(_banca with { ImpedeQuemAvaliouDeJulgarORecurso = true })).Impedida.Should().BeTrue();
    }

    [Fact]
    public async Task LerAsync_QuemAvaliouDesconhecido_Impedida()
    {
        (await LerBancaAsync(_banca with { ImpedeQuemAvaliouDeJulgarORecurso = true })).Impedida.Should().BeTrue();
    }

    [Fact]
    public async Task LerAsync_NinguemAvaliou_NaoImpedida()
    {
        _cenario.NaoConcluiuOEnvio();
        (await LerBancaAsync(_banca with { ImpedeQuemAvaliouDeJulgarORecurso = true })).Impedida.Should().BeFalse();
    }

    [Fact]
    public async Task LerAsync_SemImpedimento_NaoConsultaQuemAvaliou()
    {
        (await LerBancaAsync(_banca)).Impedida.Should().BeFalse();
        await _cenario.Avaliacoes.DidNotReceiveWithAnyArgs().ListarQuemAvaliouAsync(default!, default);
    }

    [Fact]
    public async Task LerAsync_Dedicadas_NaoConsultaParecer()
    {
        LeituraDaAptidao leitura = await LerAsync(_banca);
        leitura.PorJulgamento[_cenario.Julgamento].Parecer.Should().BeNull();
        await _cenario.Avaliacoes.DidNotReceiveWithAnyArgs().ListarDasInscricoesAsync(default!, default!, default);
    }

    [Fact]
    public async Task LerAsync_ParecerConhecido_RetornaParecer()
    {
        Guid avaliacao = AvaliacaoCom(_cenario.Vice.Pessoa);
        UltimoParecer parecer = new(Guid.CreateVersion7(), avaliacao, Guid.CreateVersion7(), _banca.Id, CenarioDaBancaQueJulga.FimDoPrazo);
        _cenario.Avaliacoes.ObterUltimoRegistradoAsync(default!, default).ReturnsForAnyArgs(parecer);
        (await LerAsync(Avaliadora())).PorJulgamento[_cenario.Julgamento].Parecer.Should().Be(ParecerDaDecisaoContestada.Conhecido(parecer));
    }

    [Fact]
    public async Task LerAsync_SemEnvio_RetornaSemParecer()
    {
        _cenario.NaoConcluiuOEnvio();
        (await LerAsync(Avaliadora())).PorJulgamento[_cenario.Julgamento].Parecer.Should().Be(ParecerDaDecisaoContestada.SemParecer);
    }

    [Fact]
    public async Task LerAsync_SemInformacao_RetornaParecerDesconhecido()
    {
        (await LerAsync(Avaliadora())).PorJulgamento[_cenario.Julgamento].Parecer.Should().Be(ParecerDaDecisaoContestada.Desconhecido);
    }

    [Fact]
    public async Task LerAsync_DuasBancas_PreservaOrdem()
    {
        BancaDeclarada outra = _banca with { Id = Guid.CreateVersion7() };
        _cenario.Composicoes.ObterDaBancaAsync(outra.Id, Arg.Any<CancellationToken>()).Returns(new ComposicaoDaBanca(outra.Id, [], []));
        LeituraDaAptidao leitura = await LerAsync(outra, _banca);
        leitura.PorJulgamento[_cenario.Julgamento].Bancas.Select(static banca => banca.Id).Should().Equal(outra.Id, _banca.Id);
    }

    [Fact]
    public async Task LerAsync_JulgamentosComMesmaBanca_LeCadaDadoUmaVez()
    {
        JulgamentoDeRecurso outro = JulgamentoDeRecurso.Abrir(_cenario.Julgamento.ProcessoSeletivoId,
            Guid.CreateVersion7(), _cenario.Julgamento.Contestada, CenarioDaBancaQueJulga.FimDoPrazo);
        BancaDeclarada segunda = _banca with { Id = Guid.CreateVersion7() };
        _cenario.Composicoes.ObterDaBancaAsync(segunda.Id, Arg.Any<CancellationToken>()).Returns(new ComposicaoDaBanca(segunda.Id, [], []));
        BancasDoRecurso bancas = Bancas(_banca, segunda);
        await Servico().LerAsync(_cenario.Julgamento.ProcessoSeletivoId, new Dictionary<JulgamentoDeRecurso, BancasDoRecurso>
        { [_cenario.Julgamento] = bancas, [outro] = bancas }, CancellationToken.None);
        await _cenario.Composicoes.Received(1).ObterDaBancaAsync(_banca.Id, Arg.Any<CancellationToken>());
        await _cenario.Composicoes.Received(1).ObterDaBancaAsync(segunda.Id, Arg.Any<CancellationToken>());
        await _cadastros.Received(1).ListarEncerradasAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        await _cenario.Julgamentos.Received(1).ContarSemDecisaoPorBancaAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LerAsync_SemJulgamentos_NaoConsulta()
    {
        _cenario.Composicoes.ClearReceivedCalls();
        _cenario.Julgamentos.ClearReceivedCalls();
        _cenario.Avaliacoes.ClearReceivedCalls();
        LeituraDaAptidao leitura = await Servico().LerAsync(Guid.CreateVersion7(), new Dictionary<JulgamentoDeRecurso, BancasDoRecurso>(), CancellationToken.None);
        leitura.PorJulgamento.Should().BeEmpty();
        leitura.SemDecisao.Should().BeEmpty();
        _cadastros.ReceivedCalls().Should().BeEmpty();
        _cenario.Composicoes.ReceivedCalls().Should().BeEmpty();
        _cenario.Julgamentos.ReceivedCalls().Should().BeEmpty();
        _cenario.Avaliacoes.ReceivedCalls().Should().BeEmpty();
        await _cenario.Julgamentos.DidNotReceiveWithAnyArgs().ContarSemDecisaoPorBancaAsync(default, default!, default);
        await _cenario.Avaliacoes.DidNotReceiveWithAnyArgs().ListarDasInscricoesAsync(default!, default!, default);
    }

    [Fact]
    public void DedicadasEDeclaracao_ConformeBancas_RetornamValores()
    {
        Bancas().Dedicadas.Should().BeFalse();
        Bancas().Declaracao.Should().BeNull();
        Bancas(_banca).Dedicadas.Should().BeTrue();
        Bancas(_banca with { BancaQueJulgaORecurso = BancaQueJulgaORecurso.PropriaBanca }).Declaracao.Should().BeNull();
        Bancas(Avaliadora() with { BancaQueJulgaORecurso = BancaQueJulgaORecurso.PropriaBanca }).Declaracao
            .Should().Be(BancaQueJulgaORecurso.PropriaBanca);
        Bancas(Avaliadora(), _banca).Dedicadas.Should().BeFalse();
    }

    private BancaDeclarada Avaliadora() => _banca with { Tipo = TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental) };

    private BancasDoRecurso Bancas(params BancaDeclarada[] bancas) =>
        new(_cenario.VersaoRegente.Id, bancas, bancas.Select(static banca => banca.Id).ToHashSet(), null) { Configuracao = _configuracao };

    private AptidaoDasBancasDoRecurso Servico() => new(_cenario.Composicoes, _cadastros,
        new QuemAvaliouAPessoa(_cenario.Avaliacoes, _cenario.Resultados, _cenario.Convocacoes, _cenario.Agenda), _cenario.Julgamentos, _cenario.Relogio);

    private Task<LeituraDaAptidao> LerAsync(params BancaDeclarada[] bancas) => Servico().LerAsync(
        _cenario.Julgamento.ProcessoSeletivoId, new Dictionary<JulgamentoDeRecurso, BancasDoRecurso>
        { [_cenario.Julgamento] = Bancas(bancas) }, CancellationToken.None);

    private async Task<BancaParaRecurso> LerBancaAsync(BancaDeclarada banca) =>
        (await LerAsync(banca)).PorJulgamento[_cenario.Julgamento].Bancas.Single();

    private Guid AvaliacaoCom(PessoaDaBanca pessoa)
    {
        Guid id = Guid.CreateVersion7();
        _cenario.Avaliacoes.ListarDasInscricoesAsync(default!, default!, default).ReturnsForAnyArgs(
            [new AvaliacaoNaAnalise(Guid.CreateVersion7(), _avaliadora, id, null, _cenario.Julgamento.InscricaoId)]);
        _cenario.Avaliacoes.ListarQuemAvaliouAsync(default!, default).ReturnsForAnyArgs(new[] { id }.ToLookup(static item => item, _ => pessoa));
        return id;
    }
}
