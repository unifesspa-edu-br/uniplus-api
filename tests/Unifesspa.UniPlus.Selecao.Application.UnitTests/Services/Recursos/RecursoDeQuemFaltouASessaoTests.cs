namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class RecursoDeQuemFaltouASessaoTests
{
    [Fact]
    public async Task Encaminhar_HeteroidentificacaoSemParecer_EscolheDedicadaComMenosRecursos()
    {
        CenarioDeRecursoDaSessao cenario = CenarioDeRecursoDaSessao.Heteroidentificacao();
        cenario.RegistrarFalta();
        cenario.Cargas(3, 1);

        DecisaoDoEncaminhamentoDaChamada decisao = await cenario.DecidirAsync();
        await cenario.EncaminharAsync();

        decisao.Situacao.Should().Be(SituacaoDoEncaminhamentoDaChamada.Escolhida);
        decisao.Banca.Should().Be(cenario.Julgadoras[1].Id);
        cenario.Julgamento.EncaminhamentoAtual!.BancaId.Should().Be(cenario.Julgadoras[1].Id);
    }

    [Fact]
    public async Task Encaminhar_BiopsicossocialSemParecer_AguardaDefinicaoDoDestino()
    {
        CenarioDeRecursoDaSessao cenario = CenarioDeRecursoDaSessao.Biopsicossocial();
        cenario.RegistrarFalta();

        DecisaoDoEncaminhamentoDaChamada decisao = await cenario.DecidirAsync();
        await cenario.EncaminharAsync();

        decisao.Situacao.Should().Be(SituacaoDoEncaminhamentoDaChamada.DestinoNaoDefinido);
        decisao.Banca.Should().BeNull();
        cenario.Julgamento.EncaminhamentoAtual.Should().BeNull();
    }

    [Fact]
    public async Task Encaminhar_AvaliadorIntegraDedicada_EscolheOutraBanca()
    {
        CenarioDeRecursoDaSessao cenario = CenarioDeRecursoDaSessao.Heteroidentificacao();
        cenario.RegistrarFalta();
        cenario.AvaliadorNaPrimeiraJulgadora();
        cenario.Cargas(0, 1);

        DecisaoDoEncaminhamentoDaChamada decisao = await cenario.DecidirAsync();
        await cenario.EncaminharAsync();

        decisao.Situacao.Should().Be(SituacaoDoEncaminhamentoDaChamada.Escolhida);
        decisao.Banca.Should().Be(cenario.Julgadoras[1].Id);
        cenario.Julgamento.EncaminhamentoAtual!.BancaId.Should().Be(cenario.Julgadoras[1].Id);
    }

    [Fact]
    public async Task Encaminhar_BiopsicossocialSemFaltaESemParecer_NaoEncontraBancaApta()
    {
        CenarioDeRecursoDaSessao cenario = CenarioDeRecursoDaSessao.Biopsicossocial();

        DecisaoDoEncaminhamentoDaChamada decisao = await cenario.DecidirAsync();
        await cenario.EncaminharAsync();

        decisao.Situacao.Should().Be(SituacaoDoEncaminhamentoDaChamada.SemBancaApta);
        decisao.Banca.Should().BeNull();
        cenario.Julgamento.EncaminhamentoAtual.Should().BeNull();
    }
}

internal sealed class CenarioDeRecursoDaSessao
{
    private readonly CenarioDoEncaminhamento _cenario = new();
    private readonly HabilitacaoComRecursoDeTeste _habilitacao = new();
    private readonly Guid _processo = Guid.CreateVersion7();
    private readonly Guid _inscricao = Guid.CreateVersion7();
    private readonly Guid _chamada = Guid.CreateVersion7();
    private readonly Guid _avaliacao = Guid.CreateVersion7();

    private CenarioDeRecursoDaSessao(BancaDaEtapa[] avaliadoras, BancaDaEtapa[] julgadoras, TipoMotivoDeDecisao tipo)
    {
        Julgadoras = julgadoras;
        ConfiguracaoPublicada configuracao = Configurar(avaliadoras, julgadoras);
        Preparar(configuracao);
        _cenario.ModoAutomatico();
        Guid etapa = configuracao.Avaliacao.Etapas.Single().Id;
        Julgamento = JulgamentoDeRecurso.Abrir(_processo, _inscricao,
            DecisaoContestada.Criar(LugarDaDecisao.DaEtapa(etapa), tipo, null, _chamada), _cenario.Relogio.GetUtcNow());
        _cenario.Recorrer(Julgamento, RecursoContraAClassificacaoDoPsr.Fim, Guid.CreateVersion7());
        _cenario.Avaliacoes.ListarDasInscricoesAsync(default!, default!, default).ReturnsForAnyArgs(
            [new AvaliacaoNaAnalise(Guid.CreateVersion7(), avaliadoras[0].Id, _avaliacao, null, _inscricao)]);
    }

    internal BancaDaEtapa[] Julgadoras { get; }

    internal JulgamentoDeRecurso Julgamento { get; }

    internal void RegistrarFalta() => _cenario.Agenda.ListarFaltasVigentesAsync(default!, default)
        .ReturnsForAnyArgs(new[] { new FaltaVigente(_avaliacao, Guid.NewGuid(), null) });

    internal static CenarioDeRecursoDaSessao Heteroidentificacao()
    {
        BancaDaEtapa[] avaliadoras = CriarBancas(TipoDeBanca.Heteroidentificacao);
        BancaDaEtapa[] dedicadas =
        [
            BancasDaChamadaDeTeste.Banca("recursos_1", TipoDeBanca.AnaliseDeRecursos, PapelDaBanca.JulgaAPrimeiraInstancia),
            BancasDaChamadaDeTeste.Banca("recursos_2", TipoDeBanca.AnaliseDeRecursos, PapelDaBanca.JulgaAPrimeiraInstancia),
        ];
        foreach (BancaDaEtapa banca in dedicadas) { banca.DeclararImpedimentoDeQuemAvaliou(true); }
        return new(avaliadoras, dedicadas, TipoMotivoDeDecisao.Heteroidentificacao);
    }

    internal static CenarioDeRecursoDaSessao Biopsicossocial()
    {
        BancaDaEtapa[] avaliadoras = CriarBancas(TipoDeBanca.AvaliacaoBiopsicossocial);
        foreach (BancaDaEtapa banca in avaliadoras)
        {
            banca.DeclararBancaQueJulgaORecurso(BancaQueJulgaORecurso.OutraBancaDaAnalise);
            banca.DeclararImpedimentoDeQuemAvaliou(true);
        }
        return new(avaliadoras, [], TipoMotivoDeDecisao.AvaliacaoBiopsicossocial);
    }

    internal void AvaliadorNaPrimeiraJulgadora()
    {
        BancaDeTeste banca = new(Julgadoras[0].Id);
        // A conta é só desta banca: as demais do cenário têm todas as mesmas pessoas.
        DesignacaoNaBanca pessoa = banca.Titular("quem-avaliou", FuncaoNaBanca.Presidencia);
        banca.Titular("vice", FuncaoNaBanca.VicePresidencia);
        banca.Titular("integrante");
        _cenario.Composicoes.ObterDaBancaAsync(Julgadoras[0].Id, Arg.Any<CancellationToken>()).Returns(banca.Composicao);
        _cenario.Avaliacoes.ListarQuemAvaliouAsync(default!, default).ReturnsForAnyArgs(
            new[] { (Id: _avaliacao, Pessoa: pessoa.Pessoa) }.ToLookup(static item => item.Id, static item => item.Pessoa));
    }

    internal void Cargas(int primeira, int segunda) => _cenario.Julgamentos.ContarSemDecisaoPorBancaAsync(default, default!, default)
        .ReturnsForAnyArgs(new Dictionary<Guid, int> { [Julgadoras[0].Id] = primeira, [Julgadoras[1].Id] = segunda });

    internal async Task<DecisaoDoEncaminhamentoDaChamada> DecidirAsync()
    {
        BancasDoRecursoDaChamada leitura = new(_cenario.Convocacoes, new ConfiguracaoVigenteDoProcesso(_cenario.Processos, _cenario.LeitorDaChamada));
        DistribuicaoDoRecursoDeChamada distribuicao = new(leitura, _cenario.Formas, _cenario.Aptidao);
        Dictionary<JulgamentoDeRecurso, BancasDoRecurso?> reunidas = await distribuicao.ReunirAsync([Julgamento], CancellationToken.None);
        return (await distribuicao.DecidirAsync(_processo, reunidas, CancellationToken.None))[Julgamento];
    }

    internal Task EncaminharAsync() => _cenario.EncaminharAsync(Julgamento);

    private static BancaDaEtapa[] CriarBancas(TipoDeBanca tipo) =>
    [
        BancasDaChamadaDeTeste.Banca("avaliadora_1", tipo),
        BancasDaChamadaDeTeste.Banca("avaliadora_2", tipo),
    ];

    private ConfiguracaoPublicada Configurar(BancaDaEtapa[] avaliadoras, BancaDaEtapa[] julgadoras)
    {
        if (julgadoras.Length == 0) { return _habilitacao.PublicarSemBancaDeRecurso(avaliadoras); }
        BancaDaEtapa[] bancas = [.. avaliadoras, .. julgadoras];
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(1, null, bancas);
        Dictionary<string, string[]?> modalidades = bancas.ToDictionary(static banca => banca.Chave.Valor, static _ => (string[]?)["LB_PPI"]);
        return _habilitacao.PublicarCom(etapa, modalidades);
    }

    private void Preparar(ConfiguracaoPublicada configuracao)
    {
        VersaoConfiguracao versao = RecursoContraAClassificacaoDoPsr.Edital(_processo, CenarioDoRecurso.BytesDoEdital(CenarioDoRecurso.Psr));
        EnvelopeReidratado lido = new EnvelopeCodec().Reidratar(versao).Value!;
        _cenario.Processos.ObterVersaoDoProcessoAsync(_processo, versao.Id, Arg.Any<CancellationToken>()).Returns(versao);
        _cenario.LeitorDaChamada.LeAVersao(Arg.Any<string>()).Returns(true);
        _cenario.LeitorDaChamada.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(new(
            configuracao, lido.Dados, lido.HashDocumento, lido.FusoHorario, lido.Retificacao, lido.Conformidade, lido.DadosDeCatalogo)));
        Convocar(versao.Id);
    }

    private void Convocar(Guid versao)
    {
        ConvocacaoView[] convocacoes =
        [
            new ConvocacaoView(Guid.CreateVersion7(), _chamada, _inscricao, 1, _processo, HabilitacaoComRecursoDeTeste.ChaveDaFase, versao,
                new(RecursoContraAClassificacaoDoPsr.PublicadoEm.AddDays(-5), RecursoContraAClassificacaoDoPsr.PublicadoEm.AddDays(-3)),
                new(Guid.CreateVersion7(), "LB_PPI", "Modalidade de teste")),
        ];
        _cenario.Convocacoes.DaInscricaoAsync(_inscricao, Arg.Any<CancellationToken>()).Returns(convocacoes);
        _cenario.Convocacoes.DasInscricoesAsync(default!, default).ReturnsForAnyArgs(convocacoes);
    }
}
