namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Testes.Compartilhado.RecursoContraAClassificacaoDoPsr;

/// <summary>
/// O recurso contra o resultado de uma chamada vai à banca que a versão da convocação declara para a pessoa, quando há uma só que
/// não dependa de saber quem a avaliou nem o que ela comprova.
/// </summary>
public sealed class EncaminhamentoDoRecursoDeUmaChamadaTests
{
    private static readonly byte[] Psr = CenarioDoRecurso.BytesDoEdital(CenarioDoRecurso.Psr);
    private static readonly Guid VersaoDoPrazo = Guid.CreateVersion7();

    private readonly CenarioDoEncaminhamento _cenario = new();
    private readonly Guid _processo = Guid.CreateVersion7();
    private readonly Guid _inscricao = Guid.CreateVersion7();
    private readonly Guid _chamada = Guid.CreateVersion7();
    private readonly List<ConvocacaoView> _convocacoes = [];
    private readonly HabilitacaoComRecursoDeTeste _habilitacao = new();

    public EncaminhamentoDoRecursoDeUmaChamadaTests()
    {
        _cenario.ModoAutomatico();
        _cenario.Convocacoes.DaInscricaoAsync(_inscricao, Arg.Any<CancellationToken>()).Returns(_convocacoes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ModoManualOuSemDefinicao_Aguarda(bool definido)
    {
        _cenario.Modo(definido ? new FormaEmVigor(FormaDeEncaminhamento.Manual, 1) : FormaEmVigor.SemDefinicao);
        Convocar(_chamada, _habilitacao.Publicar());
        JulgamentoDeRecurso julgamento = ComRecurso(_habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);

        await _cenario.EncaminharAsync(julgamento);

        julgamento.Encaminhamentos.Should().BeEmpty();
        Motivos().Should().Equal("modo manual ou não definido");
    }

    [Fact]
    public async Task BancasQueAtendem_SeguemAOrdemDeclarada()
    {
        ConfiguracaoPublicada configuracao = _habilitacao.Publicar();
        Convocar(_chamada, configuracao);
        JulgamentoDeRecurso julgamento = ComRecurso(_habilitacao.Heteroidentificacao, TipoMotivoDeDecisao.Heteroidentificacao);
        Guid[] esperadas = [.. configuracao.Avaliacao.Etapas.Single(etapa => etapa.Id == _habilitacao.Heteroidentificacao)
            .Bancas.Where(static banca => banca.Tipo.JulgaAPrimeiraInstancia).Select(static banca => banca.Id)];
        BancasDoRecursoDaChamada leitura = new(_cenario.Convocacoes, new ConfiguracaoVigenteDoProcesso(_cenario.Processos, _cenario.LeitorDaChamada));

        BancasDoRecurso? resultado = await leitura.LerAsync(julgamento, CancellationToken.None);

        resultado!.QueAtendem.Select(static banca => banca.Id).Should().Equal(esperadas);
    }

    [Fact]
    public async Task BancaCadastradaDuranteOEncaminhamento_Aguarda()
    {
        Convocar(_chamada, _habilitacao.Publicar());
        JulgamentoDeRecurso julgamento = ComRecurso(_habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);
        BancaNoCadastroDaUnidade nova = new(Guid.CreateVersion7(), _habilitacao.BancaDeRecursosDaFase, null);
        _cenario.Processos.ListarBancasNoCadastroDaUnidadeAsync(_processo, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<BancaNoCadastroDaUnidade>(), new[] { nova });

        await _cenario.EncaminharAsync(julgamento);

        julgamento.Encaminhamentos.Should().BeEmpty();
        Motivos().Should().Equal("as bancas mudaram durante o encaminhamento");
    }

    [Fact]
    public async Task OrdemDasBancasAlteradaDuranteOEncaminhamento_Aguarda()
    {
        Convocar(_chamada, _habilitacao.Publicar());
        JulgamentoDeRecurso julgamento = ComRecurso(_habilitacao.Heteroidentificacao, TipoMotivoDeDecisao.Heteroidentificacao);
        BancasDoRecursoDaChamada leitura = new(_cenario.Convocacoes, new ConfiguracaoVigenteDoProcesso(_cenario.Processos, _cenario.LeitorDaChamada));
        BancasDoRecurso antes = (await leitura.LerAsync(julgamento, CancellationToken.None))!;
        BancasDoRecurso alterada = antes with { QueAtendem = [.. antes.QueAtendem.Reverse()] };
        DistribuicaoDoRecursoDeChamada distribuicao = new(leitura, _cenario.Formas);

        Dictionary<JulgamentoDeRecurso, DecisaoDoEncaminhamentoDaChamada> decisoes =
            await distribuicao.DecidirAsync(_processo, new Dictionary<JulgamentoDeRecurso, BancasDoRecurso?> { [julgamento] = alterada }, CancellationToken.None);

        decisoes[julgamento].Motivo.Should().Be("as bancas mudaram durante o encaminhamento");
    }

    [Fact]
    public async Task Reler_VariosJulgamentosDaMesmaVersao_LeAVersaoUmaVez()
    {
        Guid versao = Convocar(_chamada, _habilitacao.Publicar());
        JulgamentoDeRecurso documental = ComRecurso(_habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);
        JulgamentoDeRecurso hetero = ComRecurso(_habilitacao.Heteroidentificacao, TipoMotivoDeDecisao.Heteroidentificacao);
        BancasDoRecursoDaChamada leitura = new(_cenario.Convocacoes, new ConfiguracaoVigenteDoProcesso(_cenario.Processos, _cenario.LeitorDaChamada));
        await leitura.LerAsync(documental, CancellationToken.None);
        _cenario.Processos.ClearReceivedCalls();

        await leitura.RelerAsync([documental, hetero], CancellationToken.None);

        await _cenario.Processos.Received(1).ObterVersaoDoProcessoAsync(_processo, versao, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UmaAnaliseContestada_EIdentificadaMesmoQuandoNaoDeclaraAModalidadeDaPessoa()
    {
        BancaDaEtapa avaliadora = BancasDaChamadaDeTeste.Banca("avaliadora_unica", TipoDeBanca.AnaliseDocumental);
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(1, null, avaliadora);
        Convocar(_chamada, _habilitacao.PublicarCom(etapa, new Dictionary<string, string[]?> { ["avaliadora_unica"] = ["AC"] }));
        JulgamentoDeRecurso julgamento = ComRecurso(etapa.Id, TipoMotivoDeDecisao.AnaliseDocumental);
        BancasDoRecursoDaChamada leitura = new(_cenario.Convocacoes, new ConfiguracaoVigenteDoProcesso(_cenario.Processos, _cenario.LeitorDaChamada));

        BancasDoRecurso? resultado = await leitura.LerAsync(julgamento, CancellationToken.None);

        resultado!.PrimeiraBancaDaAnalise.Should().Be(avaliadora.Id);
    }

    [Fact]
    public async Task PrimeiraBancaDaAnalise_EntraNasDeclaradasMesmoSemAvaliarADecisao()
    {
        BancaDaEtapa primeira = BancaDaEtapa.Criar(BancasDaChamadaDeTeste.Chave("primeira"),
            TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.AnaliseDocumental, PapelDaBanca.AvaliaOMerito,
                tiposDeDecisaoJulgados: [TipoMotivoDeDecisao.Heteroidentificacao]), BancasDeTeste.Regra());
        BancaDaEtapa avaliadora = BancasDaChamadaDeTeste.Banca("avaliadora", TipoDeBanca.AnaliseDocumental);
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(1, null, primeira, avaliadora);
        Convocar(_chamada, _habilitacao.PublicarCom(etapa, new Dictionary<string, string[]?> { ["primeira"] = ["LB_PPI"], ["avaliadora"] = ["LB_PPI"] }));
        JulgamentoDeRecurso julgamento = ComRecurso(etapa.Id, TipoMotivoDeDecisao.AnaliseDocumental);
        BancasDoRecursoDaChamada leitura = new(_cenario.Convocacoes, new ConfiguracaoVigenteDoProcesso(_cenario.Processos, _cenario.LeitorDaChamada));

        BancasDoRecurso? resultado = await leitura.LerAsync(julgamento, CancellationToken.None);
        resultado!.PrimeiraBancaDaAnalise.Should().Be(primeira.Id);
        resultado.Declaradas.Should().Contain(primeira.Id).And.Contain(avaliadora.Id);
        await _cenario.EncaminharAsync(julgamento);
        await _cenario.Composicoes.Received().TravarParaEncaminharAsync(_processo, Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(primeira.Id)), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task VariasAnalisesContestadas_UsamAMesmaRegraDeModalidade(bool outraAtendeTodas)
    {
        BancaDaEtapa primeira = BancasDaChamadaDeTeste.Banca("avaliadora_primeira", TipoDeBanca.AnaliseDocumental);
        BancaDaEtapa outra = BancasDaChamadaDeTeste.Banca("avaliadora_outra", TipoDeBanca.AnaliseDocumental);
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(1, null, primeira, outra);
        Convocar(_chamada, _habilitacao.PublicarCom(etapa, new Dictionary<string, string[]?>
        {
            ["avaliadora_primeira"] = ["LB_PPI"],
            ["avaliadora_outra"] = outraAtendeTodas ? null : ["AC"],
        }));
        JulgamentoDeRecurso julgamento = ComRecurso(etapa.Id, TipoMotivoDeDecisao.AnaliseDocumental);
        BancasDoRecursoDaChamada leitura = new(_cenario.Convocacoes, new ConfiguracaoVigenteDoProcesso(_cenario.Processos, _cenario.LeitorDaChamada));

        BancasDoRecurso? resultado = await leitura.LerAsync(julgamento, CancellationToken.None);

        resultado!.PrimeiraBancaDaAnalise.Should().Be(outraAtendeTodas ? null : primeira.Id);
    }

    [Fact]
    public async Task ChamadaSemBanca_TravaAUniaoAntesDeLerOModo()
    {
        Convocar(_chamada, _habilitacao.Publicar());
        JulgamentoDeRecurso julgamento = ComRecurso(_habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);

        await _cenario.EncaminharAsync(julgamento);

        Received.InOrder(() =>
        {
            _ = _cenario.Composicoes.TravarParaEncaminharAsync(_processo,
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(ids.Order())), Arg.Any<CancellationToken>());
            _ = _cenario.Formas.TravarAsync(_processo, Arg.Any<Guid>(), Arg.Any<CancellationToken>());
            _ = _cenario.Formas.ObterEmVigorAsync(_processo, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "Na habilitação, o recurso contra a análise documental vai à banca de recursos da fase, e os das outras duas análises aguardam")]
    public async Task Habilitacao_SoOContraAAnaliseDocumentalVai()
    {
        Guid versao = Convocar(_chamada, _habilitacao.Publicar());
        JulgamentoDeRecurso documental = ComRecurso(_habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);
        JulgamentoDeRecurso heteroidentificacao = ComRecurso(_habilitacao.Heteroidentificacao, TipoMotivoDeDecisao.Heteroidentificacao);
        JulgamentoDeRecurso biopsicossocial = ComRecurso(_habilitacao.Biopsicossocial, TipoMotivoDeDecisao.AvaliacaoBiopsicossocial);

        await _cenario.EncaminharAsync(documental, heteroidentificacao, biopsicossocial);

        documental.Encaminhamentos.Select(static encaminhamento => (encaminhamento.BancaId, encaminhamento.VersaoRegenteId))
            .Should().Equal((_habilitacao.BancaDeRecursosDaFase, versao));
        heteroidentificacao.Encaminhamentos.Should().BeEmpty();
        biopsicossocial.Encaminhamentos.Should().BeEmpty();
        Motivos().Should().Equal("mais de uma banca apta", "mais de uma banca apta");
    }

    [Fact(DisplayName = "A única banca que atende, encerrada, não recebe o recurso da chamada")]
    public async Task BancaEncerrada_Aguarda()
    {
        Convocar(_chamada, _habilitacao.Publicar());
        JulgamentoDeRecurso julgamento = ComRecurso(_habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);
        _cenario.Encerradas(_habilitacao.BancaDeRecursosDaFase);

        await _cenario.EncaminharAsync(julgamento);

        julgamento.Encaminhamentos.Should().BeEmpty();
        Motivos().Should().Equal("banca encerrada");
    }

    [Fact(DisplayName = "Com várias bancas que atendem, encerrar todas menos uma não faz o recurso ir à que sobrou")]
    public async Task VariasBancasQueAtendem_ContamTambemAsEncerradas()
    {
        Convocar(_chamada, _habilitacao.Publicar());
        JulgamentoDeRecurso julgamento = ComRecurso(_habilitacao.Heteroidentificacao, TipoMotivoDeDecisao.Heteroidentificacao);
        _cenario.Cadastros.ListarEncerradasAsync(default, default!, default)
            .ReturnsForAnyArgs(chamada => chamada.ArgAt<IReadOnlyCollection<Guid>>(1).Skip(1).ToHashSet());

        await _cenario.EncaminharAsync(julgamento);

        julgamento.Encaminhamentos.Should().BeEmpty();
        Motivos().Should().Equal("mais de uma banca apta");
    }

    [Fact(DisplayName = "A versão e a banca são as da convocação, mesmo que o edital em vigor e o prazo sejam de outra versão")]
    public async Task VersaoDaChamada_PrevaleceSobreAVigenteEADoPrazo()
    {
        Guid versao = Convocar(_chamada, _habilitacao.Publicar());
        JulgamentoDeRecurso julgamento = ComRecurso(_habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);
        _cenario.Vigora(julgamento, Psr);

        await _cenario.EncaminharAsync(julgamento);

        julgamento.EncaminhamentoAtual?.VersaoRegenteId.Should().Be(versao).And.NotBe(VersaoDoPrazo);
        await _cenario.Processos.DidNotReceive().ObterVersaoVigenteAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Com duas chamadas da mesma inscrição, vale a convocação da chamada do recurso")]
    public async Task DuasChamadas_ValeAChamadaDoRecurso()
    {
        Convocar(Guid.CreateVersion7(), _habilitacao.Publicar());
        Guid versao = Convocar(_chamada, _habilitacao.Publicar());
        JulgamentoDeRecurso julgamento = ComRecurso(_habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);

        await _cenario.EncaminharAsync(julgamento);

        julgamento.EncaminhamentoAtual?.VersaoRegenteId.Should().Be(versao);
    }

    [Fact(DisplayName = "Três decisões da mesma pessoa leem a convocação uma vez e a versão só antes e depois da trava")]
    public async Task TresDecisoes_LeemAVersaoSoAntesEDepoisDaTrava()
    {
        Guid versao = Convocar(_chamada, _habilitacao.Publicar());

        await _cenario.EncaminharAsync(
            ComRecurso(_habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental),
            ComRecurso(_habilitacao.Heteroidentificacao, TipoMotivoDeDecisao.Heteroidentificacao),
            ComRecurso(_habilitacao.Biopsicossocial, TipoMotivoDeDecisao.AvaliacaoBiopsicossocial));

        await _cenario.Convocacoes.Received(1).DaInscricaoAsync(_inscricao, Arg.Any<CancellationToken>());
        await _cenario.Processos.Received(2).ObterVersaoDoProcessoAsync(_processo, versao, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Repetir a mensagem não cria outro encaminhamento nem lê a convocação de quem já tem banca")]
    public async Task Repetida_NaoDuplica()
    {
        Convocar(_chamada, _habilitacao.Publicar());
        JulgamentoDeRecurso julgamento = ComRecurso(_habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);
        await _cenario.EncaminharAsync(julgamento);
        _cenario.Convocacoes.ClearReceivedCalls();

        await _cenario.EncaminharAsync(julgamento);

        julgamento.Encaminhamentos.Should().ContainSingle();
        await _cenario.Convocacoes.DidNotReceive().DaInscricaoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Sem a convocação na chamada do recurso, o julgamento aguarda sem erro")]
    public async Task SemConvocacao_Aguarda()
    {
        Convocar(Guid.CreateVersion7(), _habilitacao.Publicar());
        JulgamentoDeRecurso julgamento = ComRecurso(_habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);

        await _cenario.EncaminharAsync(julgamento);

        julgamento.Encaminhamentos.Should().BeEmpty();
        Motivos().Should().Equal("convocação não encontrada");
    }

    [Theory(DisplayName = "A única banca que atende só a recebe quando isso não depende de quem avaliou a pessoa nem do que ela comprova")]
    [InlineData(true, "LB_PPI", "falta saber quem avaliou a pessoa")]
    [InlineData(false, "AC", "nenhuma banca apta")]
    public async Task BancaUnicaQueNaoBasta_Aguarda(bool impede, string modalidadeAtendida, string motivo)
    {
        Convocar(_chamada, _habilitacao.Publicar(impede, modalidadeAtendida));
        JulgamentoDeRecurso julgamento = ComRecurso(_habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);

        await _cenario.EncaminharAsync(julgamento);

        julgamento.Encaminhamentos.Should().BeEmpty();
        Motivos().Should().Equal(motivo);
    }

    [Fact(DisplayName = "A única banca que atende só algumas categorias de candidato não recebe o recurso sem saber o que a pessoa comprova")]
    public async Task BancaUnicaDeUmaCategoria_Aguarda()
    {
        Convocar(_chamada, _habilitacao.PublicarComAvaliadoraDeUmaCategoria());
        JulgamentoDeRecurso julgamento = ComRecurso(LugarDaDecisao.DaFase(_habilitacao.Fase), TipoMotivoDeDecisao.AnaliseDocumental);

        await _cenario.EncaminharAsync(julgamento);

        julgamento.Encaminhamentos.Should().BeEmpty();
        Motivos().Should().Equal("nenhuma banca apta");
    }

    [Fact(DisplayName = "A versão da convocação que não pode ser lida é erro, para a mensagem se repetir")]
    public async Task VersaoIlegivel_Falha()
    {
        Convocar(_chamada, _habilitacao.Publicar());
        _cenario.LeitorDaChamada.LeAVersao(Arg.Any<string>()).Returns(false);
        JulgamentoDeRecurso julgamento = ComRecurso(_habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);

        await _cenario.Awaiting(cenario => cenario.EncaminharAsync(julgamento)).Should().ThrowAsync<InvalidOperationException>();

        julgamento.Encaminhamentos.Should().BeEmpty();
    }

    /// <summary>Convoca a pessoa na chamada pela versão que declara a configuração dada, e devolve essa versão.</summary>
    private Guid Convocar(Guid chamada, ConfiguracaoPublicada configuracao)
    {
        VersaoConfiguracao versao = Edital(_processo, Psr);
        EnvelopeReidratado lido = new EnvelopeCodec().Reidratar(versao).ValorEsperado();
        _cenario.Processos.ObterVersaoDoProcessoAsync(_processo, versao.Id, Arg.Any<CancellationToken>()).Returns(versao);
        _cenario.LeitorDaChamada.LeAVersao(Arg.Any<string>()).Returns(true);
        _cenario.LeitorDaChamada.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(new EnvelopeReidratado(
            configuracao, lido.Dados, lido.HashDocumento, lido.FusoHorario, lido.Retificacao, lido.Conformidade, lido.DadosDeCatalogo)));
        _convocacoes.Add(new(
            Guid.CreateVersion7(), chamada, _inscricao, 1, _processo, HabilitacaoComRecursoDeTeste.ChaveDaFase, versao.Id,
            new(PublicadoEm.AddDays(-5), PublicadoEm.AddDays(-3)), new(Guid.CreateVersion7(), "LB_PPI", "Modalidade de teste")));
        return versao.Id;
    }

    private JulgamentoDeRecurso ComRecurso(Guid etapa, TipoMotivoDeDecisao tipo) => ComRecurso(LugarDaDecisao.DaEtapa(etapa), tipo);

    private JulgamentoDeRecurso ComRecurso(LugarDaDecisao lugar, TipoMotivoDeDecisao tipo)
    {
        JulgamentoDeRecurso julgamento = JulgamentoDeRecurso.Abrir(
            _processo, _inscricao, DecisaoContestada.Criar(lugar, tipo, alvo: null, _chamada),
            _cenario.Relogio.GetUtcNow());
        _cenario.Recorrer(julgamento, Fim, VersaoDoPrazo);
        return julgamento;
    }

    private IEnumerable<object?> Motivos() => _cenario.Logger.Registros.Select(static registro =>
        registro.Propriedades.Single(static propriedade => propriedade.Key == "Motivo").Value);
}
