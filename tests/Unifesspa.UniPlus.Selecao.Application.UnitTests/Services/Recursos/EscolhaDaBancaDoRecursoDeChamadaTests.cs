namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class EscolhaDaBancaDoRecursoDeChamadaTests
{
    private readonly CenarioDoEncaminhamento _cenario = new();
    private readonly HabilitacaoComRecursoDeTeste _habilitacao = new();
    private readonly Guid _processo = Guid.CreateVersion7();
    private readonly Guid _inscricao = Guid.CreateVersion7();
    private readonly Guid _chamada = Guid.CreateVersion7();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ModoManualOuNaoDefinido_NaoLeAptidao(bool manual)
    {
        _cenario.Modo(manual ? new FormaEmVigor(FormaDeEncaminhamento.Manual, 1) : FormaEmVigor.SemDefinicao);
        JulgamentoDeRecurso julgamento = Preparar();
        _cenario.Composicoes.ClearReceivedCalls();

        await _cenario.EncaminharAsync(julgamento);

        julgamento.Encaminhamentos.Should().BeEmpty();
        await _cenario.Composicoes.DidNotReceiveWithAnyArgs().ObterDaBancaAsync(default, default);
        await _cenario.Julgamentos.DidNotReceiveWithAnyArgs().ContarSemDecisaoPorBancaAsync(default, default!, default);
    }

    [Fact]
    public async Task Composicao_LeDepoisDasTravasEDaReleitura()
    {
        _cenario.ModoAutomatico();
        JulgamentoDeRecurso julgamento = Preparar();
        List<string> ordem = AnotarALeitura();

        await _cenario.EncaminharAsync(julgamento);

        ordem.Should().Contain("composição");
        ordem.TakeWhile(static passo => passo != "composição").Should().Equal("versão", "trava das bancas", "trava do modo", "versão");
        ordem.SkipWhile(static passo => passo != "composição").Should().OnlyContain(static passo => passo == "composição");
    }

    [Fact]
    public async Task BancasDedicadas_EscolheAMenorCarga()
    {
        _cenario.ModoAutomatico();
        ConfiguracaoPublicada configuracao = _habilitacao.Publicar();
        Guid[] bancas = PrepararBancasDedicadas(configuracao);
        Preparar(configuracao);
        _cenario.Julgamentos.ContarSemDecisaoPorBancaAsync(default, default!, default)
            .ReturnsForAnyArgs(new Dictionary<Guid, int> { [bancas[0]] = 3, [bancas[1]] = 1, [bancas[2]] = 2 });
        JulgamentoDeRecurso julgamento = AbrirHeteroidentificacao();

        await _cenario.EncaminharAsync(julgamento);

        julgamento.EncaminhamentoAtual!.BancaId.Should().Be(bancas[1]);
    }

    [Fact]
    public async Task BancasDedicadas_CadastradaPelaUnidadeComMenorCarga_RecebeRecurso()
    {
        _cenario.ModoAutomatico();
        ConfiguracaoPublicada configuracao = _habilitacao.Publicar();
        Guid[] bancas = PrepararBancasDedicadas(configuracao);
        Guid cadastrada = Guid.CreateVersion7();
        _cenario.Processos.ListarBancasNoCadastroDaUnidadeAsync(_processo, Arg.Any<CancellationToken>())
            .Returns(new[] { new BancaNoCadastroDaUnidade(cadastrada, bancas[0], "Banca de teste") });
        Preparar(configuracao);
        _cenario.Julgamentos.ContarSemDecisaoPorBancaAsync(_processo, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, int> { [bancas[0]] = 3, [bancas[1]] = 2, [bancas[2]] = 2, [cadastrada] = 1 });
        JulgamentoDeRecurso julgamento = AbrirHeteroidentificacao();
        await _cenario.EncaminharAsync(julgamento);
        (julgamento.EncaminhamentoAtual?.BancaId).Should().Be(cadastrada);
    }

    [Fact]
    public async Task BancasDedicadas_ComCargasIguais_SeguemAOrdemDaDeclaracao()
    {
        _cenario.ModoAutomatico();
        ConfiguracaoPublicada configuracao = _habilitacao.Publicar();
        Guid[] bancas = PrepararBancasDedicadas(configuracao);
        Preparar(configuracao);
        JulgamentoDeRecurso julgamento = AbrirHeteroidentificacao();

        await _cenario.EncaminharAsync(julgamento);

        julgamento.EncaminhamentoAtual!.BancaId.Should().Be(bancas[0]);
    }

    [Fact]
    public async Task BancasDedicadas_ImpedidaNaoRecebe()
    {
        _cenario.ModoAutomatico();
        ConfiguracaoPublicada configuracao = _habilitacao.Publicar();
        Guid[] bancas = PrepararBancasDedicadas(configuracao);
        configuracao.Avaliacao.Etapas.Single(etapa => etapa.Id == _habilitacao.Heteroidentificacao)
            .Bancas.Single(banca => banca.Id == bancas[0]).DeclararImpedimentoDeQuemAvaliou(true);
        Preparar(configuracao);
        JulgamentoDeRecurso julgamento = AbrirHeteroidentificacao();

        await _cenario.EncaminharAsync(julgamento);

        julgamento.EncaminhamentoAtual!.BancaId.Should().Be(bancas[1]);
    }

    [Fact(DisplayName = "Entre as bancas dedicadas, a única não encerrada recebe o recurso")]
    public async Task BancasDedicadas_ComUmaAberta_EscolheABancaAberta()
    {
        _cenario.ModoAutomatico();
        ConfiguracaoPublicada configuracao = _habilitacao.Publicar();
        Guid[] bancas = PrepararBancasDedicadas(configuracao);
        _cenario.Encerradas(bancas[0], bancas[2]);
        Preparar(configuracao);
        JulgamentoDeRecurso julgamento = AbrirHeteroidentificacao();

        await _cenario.EncaminharAsync(julgamento);

        julgamento.EncaminhamentoAtual!.BancaId.Should().Be(bancas[1]);
    }

    [Fact]
    public async Task DoisJulgamentos_DividemACarga()
    {
        _cenario.ModoAutomatico();
        ConfiguracaoPublicada configuracao = _habilitacao.Publicar();
        Guid[] bancas = PrepararBancasDedicadas(configuracao);
        Preparar(configuracao);
        JulgamentoDeRecurso primeiro = AbrirHeteroidentificacao();
        JulgamentoDeRecurso segundo = AbrirHeteroidentificacao();

        await _cenario.EncaminharAsync(primeiro, segundo);

        primeiro.EncaminhamentoAtual!.BancaId.Should().Be(bancas[0]);
        segundo.EncaminhamentoAtual!.BancaId.Should().Be(bancas[1]);
    }

    private List<string> AnotarALeitura()
    {
        List<string> ordem = [];
        _cenario.Processos.When(static processos => processos.ObterVersaoDoProcessoAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()))
            .Do(_ => ordem.Add("versão"));
        _cenario.Composicoes.When(static composicoes => composicoes.TravarParaEncaminharAsync(
            Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())).Do(_ => ordem.Add("trava das bancas"));
        _cenario.Formas.When(static formas => formas.TravarAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()))
            .Do(_ => ordem.Add("trava do modo"));
        _cenario.Composicoes.When(static composicoes => composicoes.ObterDaBancaAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()))
            .Do(_ => ordem.Add("composição"));
        return ordem;
    }

    private Guid[] PrepararBancasDedicadas(ConfiguracaoPublicada configuracao)
    {
        BancaDaEtapa[] bancas = [.. configuracao.Avaliacao.Etapas.Single(etapa => etapa.Id == _habilitacao.Heteroidentificacao)
            .Bancas.Where(static banca => banca.Tipo.JulgaAPrimeiraInstancia)];
        foreach (BancaDaEtapa banca in bancas) { banca.DeclararImpedimentoDeQuemAvaliou(false); }
        return [.. bancas.Select(static banca => banca.Id)];
    }

    private JulgamentoDeRecurso AbrirHeteroidentificacao()
    {
        JulgamentoDeRecurso julgamento = JulgamentoDeRecurso.Abrir(_processo, _inscricao,
            DecisaoContestada.Criar(LugarDaDecisao.DaEtapa(_habilitacao.Heteroidentificacao), TipoMotivoDeDecisao.Heteroidentificacao, null, _chamada),
            _cenario.Relogio.GetUtcNow());
        _cenario.Recorrer(julgamento, RecursoContraAClassificacaoDoPsr.Fim, Guid.CreateVersion7());
        return julgamento;
    }

    private JulgamentoDeRecurso Preparar()
    {
        ConfiguracaoPublicada configuracao = _habilitacao.Publicar();
        Preparar(configuracao);
        return Abrir();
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
            new(Guid.CreateVersion7(), _chamada, _inscricao, 1, _processo, HabilitacaoComRecursoDeTeste.ChaveDaFase, versao,
                new(RecursoContraAClassificacaoDoPsr.PublicadoEm.AddDays(-5), RecursoContraAClassificacaoDoPsr.PublicadoEm.AddDays(-3)),
                new(Guid.CreateVersion7(), "LB_PPI", "Modalidade de teste")),
        ];
        _cenario.Convocacoes.DaInscricaoAsync(_inscricao, Arg.Any<CancellationToken>()).Returns(convocacoes);
        _cenario.Convocacoes.DasInscricoesAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(_inscricao)),
            Arg.Any<CancellationToken>()).Returns(convocacoes);
    }

    private JulgamentoDeRecurso Abrir()
    {
        JulgamentoDeRecurso julgamento = JulgamentoDeRecurso.Abrir(_processo, _inscricao,
            DecisaoContestada.Criar(LugarDaDecisao.DaEtapa(_habilitacao.Documental), TipoMotivoDeDecisao.AnaliseDocumental, null, _chamada),
            _cenario.Relogio.GetUtcNow());
        _cenario.Recorrer(julgamento, RecursoContraAClassificacaoDoPsr.Fim, Guid.CreateVersion7());
        return julgamento;
    }
}
