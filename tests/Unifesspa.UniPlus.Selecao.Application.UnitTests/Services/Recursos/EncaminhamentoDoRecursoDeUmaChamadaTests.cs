namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O recurso contra o resultado de uma chamada vai à banca que a versão da convocação declara para a pessoa, quando há uma só que
/// não dependa de saber quem a avaliou nem o que ela comprova.
/// </summary>
public sealed class EncaminhamentoDoRecursoDeUmaChamadaTests
{
    private readonly CenarioDoRecursoDeUmaChamada _apoio = new();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ModoManualOuSemDefinicao_Aguarda(bool definido)
    {
        _apoio.Cenario.Modo(definido ? new FormaEmVigor(FormaDeEncaminhamento.Manual, 1) : FormaEmVigor.SemDefinicao);
        _apoio.Convocar(_apoio.Chamada, _apoio.Habilitacao.Publicar());
        JulgamentoDeRecurso julgamento = _apoio.ComRecurso(_apoio.Habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);

        await _apoio.Cenario.EncaminharAsync(julgamento);

        julgamento.Encaminhamentos.Should().BeEmpty();
        _apoio.Motivos().Should().Equal("modo manual ou não definido");
    }

    [Fact]
    public async Task BancasQueAtendem_SeguemAOrdemDeclarada()
    {
        ConfiguracaoPublicada configuracao = _apoio.Habilitacao.Publicar();
        _apoio.Convocar(_apoio.Chamada, configuracao);
        JulgamentoDeRecurso julgamento = _apoio.ComRecurso(_apoio.Habilitacao.Heteroidentificacao, TipoMotivoDeDecisao.Heteroidentificacao);
        Guid[] esperadas = [.. configuracao.Avaliacao.Etapas.Single(etapa => etapa.Id == _apoio.Habilitacao.Heteroidentificacao)
            .Bancas.Where(static banca => banca.Tipo.JulgaAPrimeiraInstancia).Select(static banca => banca.Id)];
        BancasDoRecursoDaChamada leitura = new(_apoio.Cenario.Convocacoes, new ConfiguracaoVigenteDoProcesso(_apoio.Cenario.Processos, _apoio.Cenario.LeitorDaChamada));

        BancasDoRecurso? resultado = await leitura.LerAsync(julgamento, CancellationToken.None);

        resultado!.QueAtendem.Select(static banca => banca.Id).Should().Equal(esperadas);
    }

    [Fact]
    public async Task BancaCadastradaDuranteOEncaminhamento_Aguarda()
    {
        _apoio.Convocar(_apoio.Chamada, _apoio.Habilitacao.Publicar());
        JulgamentoDeRecurso julgamento = _apoio.ComRecurso(_apoio.Habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);
        BancaNoCadastroDaUnidade nova = new(Guid.CreateVersion7(), _apoio.Habilitacao.BancaDeRecursosDaFase, null);
        _apoio.Cenario.Processos.ListarBancasNoCadastroDaUnidadeAsync(_apoio.Processo, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<BancaNoCadastroDaUnidade>(), new[] { nova });

        await _apoio.Cenario.EncaminharAsync(julgamento);

        julgamento.Encaminhamentos.Should().BeEmpty();
        _apoio.Motivos().Should().Equal("as bancas mudaram durante o encaminhamento");
    }

    [Fact]
    public async Task OrdemDasBancasAlteradaDuranteOEncaminhamento_Aguarda()
    {
        _apoio.Convocar(_apoio.Chamada, _apoio.Habilitacao.Publicar());
        JulgamentoDeRecurso julgamento = _apoio.ComRecurso(_apoio.Habilitacao.Heteroidentificacao, TipoMotivoDeDecisao.Heteroidentificacao);
        BancasDoRecursoDaChamada leitura = new(_apoio.Cenario.Convocacoes, new ConfiguracaoVigenteDoProcesso(_apoio.Cenario.Processos, _apoio.Cenario.LeitorDaChamada));
        BancasDoRecurso antes = (await leitura.LerAsync(julgamento, CancellationToken.None))!;
        BancasDoRecurso alterada = antes with { QueAtendem = [.. antes.QueAtendem.Reverse()] };
        DistribuicaoDoRecursoDeChamada distribuicao = new(leitura, _apoio.Cenario.Formas, _apoio.Cenario.Aptidao);

        Dictionary<JulgamentoDeRecurso, DecisaoDoEncaminhamentoDaChamada> decisoes =
            await distribuicao.DecidirAsync(_apoio.Processo, new Dictionary<JulgamentoDeRecurso, BancasDoRecurso?> { [julgamento] = alterada }, CancellationToken.None);

        decisoes[julgamento].Situacao.Should().Be(SituacaoDoEncaminhamentoDaChamada.BancasMudaram);
    }

    [Fact]
    public async Task Reler_VariosJulgamentosDaMesmaVersao_LeAVersaoUmaVez()
    {
        Guid versao = _apoio.Convocar(_apoio.Chamada, _apoio.Habilitacao.Publicar());
        JulgamentoDeRecurso documental = _apoio.ComRecurso(_apoio.Habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);
        JulgamentoDeRecurso hetero = _apoio.ComRecurso(_apoio.Habilitacao.Heteroidentificacao, TipoMotivoDeDecisao.Heteroidentificacao);
        BancasDoRecursoDaChamada leitura = new(_apoio.Cenario.Convocacoes, new ConfiguracaoVigenteDoProcesso(_apoio.Cenario.Processos, _apoio.Cenario.LeitorDaChamada));
        await leitura.LerAsync(documental, CancellationToken.None);
        _apoio.Cenario.Processos.ClearReceivedCalls();

        await leitura.RelerAsync([documental, hetero], CancellationToken.None);

        await _apoio.Cenario.Processos.Received(1).ObterVersaoDoProcessoAsync(_apoio.Processo, versao, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UmaAnaliseContestada_EIdentificadaMesmoQuandoNaoDeclaraAModalidadeDaPessoa()
    {
        BancaDaEtapa avaliadora = BancasDaChamadaDeTeste.Banca("avaliadora_unica", TipoDeBanca.AnaliseDocumental);
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(1, null, avaliadora);
        _apoio.Convocar(_apoio.Chamada, _apoio.Habilitacao.PublicarCom(etapa, new Dictionary<string, string[]?> { ["avaliadora_unica"] = ["AC"] }));
        JulgamentoDeRecurso julgamento = _apoio.ComRecurso(etapa.Id, TipoMotivoDeDecisao.AnaliseDocumental);
        BancasDoRecursoDaChamada leitura = new(_apoio.Cenario.Convocacoes, new ConfiguracaoVigenteDoProcesso(_apoio.Cenario.Processos, _apoio.Cenario.LeitorDaChamada));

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
        _apoio.Convocar(_apoio.Chamada, _apoio.Habilitacao.PublicarCom(etapa, new Dictionary<string, string[]?> { ["primeira"] = ["LB_PPI"], ["avaliadora"] = ["LB_PPI"] }));
        JulgamentoDeRecurso julgamento = _apoio.ComRecurso(etapa.Id, TipoMotivoDeDecisao.AnaliseDocumental);
        BancasDoRecursoDaChamada leitura = new(_apoio.Cenario.Convocacoes, new ConfiguracaoVigenteDoProcesso(_apoio.Cenario.Processos, _apoio.Cenario.LeitorDaChamada));

        BancasDoRecurso? resultado = await leitura.LerAsync(julgamento, CancellationToken.None);
        resultado!.PrimeiraBancaDaAnalise.Should().Be(primeira.Id);
        resultado.Declaradas.Should().Contain(primeira.Id).And.Contain(avaliadora.Id);
        await _apoio.Cenario.EncaminharAsync(julgamento);
        await _apoio.Cenario.Composicoes.Received().TravarParaEncaminharAsync(_apoio.Processo, Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(primeira.Id)), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task VariasAnalisesContestadas_UsamAMesmaRegraDeModalidade(bool outraAtendeTodas)
    {
        BancaDaEtapa primeira = BancasDaChamadaDeTeste.Banca("avaliadora_primeira", TipoDeBanca.AnaliseDocumental);
        BancaDaEtapa outra = BancasDaChamadaDeTeste.Banca("avaliadora_outra", TipoDeBanca.AnaliseDocumental);
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(1, null, primeira, outra);
        _apoio.Convocar(_apoio.Chamada, _apoio.Habilitacao.PublicarCom(etapa, new Dictionary<string, string[]?>
        {
            ["avaliadora_primeira"] = ["LB_PPI"],
            ["avaliadora_outra"] = outraAtendeTodas ? null : ["AC"],
        }));
        JulgamentoDeRecurso julgamento = _apoio.ComRecurso(etapa.Id, TipoMotivoDeDecisao.AnaliseDocumental);
        BancasDoRecursoDaChamada leitura = new(_apoio.Cenario.Convocacoes, new ConfiguracaoVigenteDoProcesso(_apoio.Cenario.Processos, _apoio.Cenario.LeitorDaChamada));

        BancasDoRecurso? resultado = await leitura.LerAsync(julgamento, CancellationToken.None);

        resultado!.PrimeiraBancaDaAnalise.Should().Be(outraAtendeTodas ? null : primeira.Id);
    }

    [Fact]
    public async Task ChamadaSemBanca_TravaAUniaoAntesDeLerOModo()
    {
        _apoio.Convocar(_apoio.Chamada, _apoio.Habilitacao.Publicar());
        JulgamentoDeRecurso julgamento = _apoio.ComRecurso(_apoio.Habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);

        await _apoio.Cenario.EncaminharAsync(julgamento);

        Received.InOrder(() =>
        {
            _ = _apoio.Cenario.Composicoes.TravarParaEncaminharAsync(_apoio.Processo,
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(ids.Order())), Arg.Any<CancellationToken>());
            _ = _apoio.Cenario.Formas.TravarAsync(_apoio.Processo, Arg.Any<Guid>(), Arg.Any<CancellationToken>());
            _ = _apoio.Cenario.Formas.ObterEmVigorAsync(_apoio.Processo, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "Na habilitação, o recurso contra a análise documental vai à banca de recursos da fase, e os das outras duas análises aguardam")]
    public async Task Habilitacao_SoOContraAAnaliseDocumentalVai()
    {
        Guid versao = _apoio.Convocar(_apoio.Chamada, _apoio.Habilitacao.Publicar());
        JulgamentoDeRecurso documental = _apoio.ComRecurso(_apoio.Habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);
        JulgamentoDeRecurso heteroidentificacao = _apoio.ComRecurso(_apoio.Habilitacao.Heteroidentificacao, TipoMotivoDeDecisao.Heteroidentificacao);
        JulgamentoDeRecurso biopsicossocial = _apoio.ComRecurso(_apoio.Habilitacao.Biopsicossocial, TipoMotivoDeDecisao.AvaliacaoBiopsicossocial);

        await _apoio.Cenario.EncaminharAsync(documental, heteroidentificacao, biopsicossocial);

        documental.Encaminhamentos.Select(static encaminhamento => (encaminhamento.BancaId, encaminhamento.VersaoRegenteId))
            .Should().Equal((_apoio.Habilitacao.BancaDeRecursosDaFase, versao));
        heteroidentificacao.Encaminhamentos.Should().BeEmpty();
        biopsicossocial.Encaminhamentos.Should().BeEmpty();
        _apoio.Motivos().Should().Equal("nenhuma banca apta", "nenhuma banca apta");
    }

    [Fact(DisplayName = "A única banca que atende, encerrada, não recebe o recurso da chamada")]
    public async Task BancaEncerrada_Aguarda()
    {
        _apoio.Convocar(_apoio.Chamada, _apoio.Habilitacao.Publicar());
        JulgamentoDeRecurso julgamento = _apoio.ComRecurso(_apoio.Habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);
        _apoio.Cenario.Encerradas(_apoio.Habilitacao.BancaDeRecursosDaFase);

        await _apoio.Cenario.EncaminharAsync(julgamento);

        julgamento.Encaminhamentos.Should().BeEmpty();
        _apoio.Motivos().Should().Equal("nenhuma banca apta");
    }

    [Fact(DisplayName = "Com várias bancas, a aberta impedida não recebe o recurso")]
    public async Task VariasBancasQueAtendem_AbertaImpedidaAguarda()
    {
        _apoio.Convocar(_apoio.Chamada, _apoio.Habilitacao.Publicar());
        JulgamentoDeRecurso julgamento = _apoio.ComRecurso(_apoio.Habilitacao.Heteroidentificacao, TipoMotivoDeDecisao.Heteroidentificacao);
        _apoio.Cenario.Cadastros.ListarEncerradasAsync(default, default!, default)
            .ReturnsForAnyArgs(chamada => chamada.ArgAt<IReadOnlyCollection<Guid>>(1).Skip(1).ToHashSet());

        await _apoio.Cenario.EncaminharAsync(julgamento);

        julgamento.Encaminhamentos.Should().BeEmpty();
        _apoio.Motivos().Should().Equal("nenhuma banca apta");
    }

    [Fact(DisplayName = "A versão e a banca são as da convocação, mesmo que o edital em vigor e o prazo sejam de outra versão")]
    public async Task VersaoDaChamada_PrevaleceSobreAVigenteEADoPrazo()
    {
        Guid versao = _apoio.Convocar(_apoio.Chamada, _apoio.Habilitacao.Publicar());
        JulgamentoDeRecurso julgamento = _apoio.ComRecurso(_apoio.Habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);
        _apoio.Cenario.Vigora(julgamento, CenarioDoRecursoDeUmaChamada.Psr);

        await _apoio.Cenario.EncaminharAsync(julgamento);

        julgamento.EncaminhamentoAtual?.VersaoRegenteId.Should().Be(versao).And.NotBe(CenarioDoRecursoDeUmaChamada.VersaoDoPrazo);
        await _apoio.Cenario.Processos.DidNotReceive().ObterVersaoVigenteAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Com duas chamadas da mesma inscrição, vale a convocação da chamada do recurso")]
    public async Task DuasChamadas_ValeAChamadaDoRecurso()
    {
        _apoio.Convocar(Guid.CreateVersion7(), _apoio.Habilitacao.Publicar());
        Guid versao = _apoio.Convocar(_apoio.Chamada, _apoio.Habilitacao.Publicar());
        JulgamentoDeRecurso julgamento = _apoio.ComRecurso(_apoio.Habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);

        await _apoio.Cenario.EncaminharAsync(julgamento);

        julgamento.EncaminhamentoAtual?.VersaoRegenteId.Should().Be(versao);
    }

    [Fact(DisplayName = "Três decisões da mesma pessoa leem a convocação uma vez e a versão só antes e depois da trava")]
    public async Task TresDecisoes_LeemAVersaoSoAntesEDepoisDaTrava()
    {
        Guid versao = _apoio.Convocar(_apoio.Chamada, _apoio.Habilitacao.Publicar());

        await _apoio.Cenario.EncaminharAsync(
            _apoio.ComRecurso(_apoio.Habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental),
            _apoio.ComRecurso(_apoio.Habilitacao.Heteroidentificacao, TipoMotivoDeDecisao.Heteroidentificacao),
            _apoio.ComRecurso(_apoio.Habilitacao.Biopsicossocial, TipoMotivoDeDecisao.AvaliacaoBiopsicossocial));

        await _apoio.Cenario.Convocacoes.Received(1).DasInscricoesAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1 && ids.Contains(_apoio.Inscricao)), Arg.Any<CancellationToken>());
        await _apoio.Cenario.Convocacoes.DidNotReceive().DaInscricaoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _apoio.Cenario.Processos.Received(2).ObterVersaoDoProcessoAsync(_apoio.Processo, versao, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Reunir_VariasInscricoesSemConvocacao_LeUmaVezSemRepetirInscricoes()
    {
        _apoio.Habilitacao.Publicar();
        Guid outra = Guid.CreateVersion7();
        JulgamentoDeRecurso primeiro = _apoio.ComRecurso(_apoio.Habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);
        JulgamentoDeRecurso repetido = _apoio.ComRecurso(_apoio.Habilitacao.Heteroidentificacao, TipoMotivoDeDecisao.Heteroidentificacao);
        JulgamentoDeRecurso segundo = JulgamentoDeRecurso.Abrir(_apoio.Processo, outra, primeiro.Contestada, _apoio.Cenario.Relogio.GetUtcNow());
        DistribuicaoDoRecursoDeChamada distribuicao = Distribuicao();

        Dictionary<JulgamentoDeRecurso, BancasDoRecurso?> resultado = await distribuicao.ReunirAsync([primeiro, repetido, segundo], CancellationToken.None);
        await distribuicao.ReunirAsync([segundo, primeiro], CancellationToken.None);

        resultado.Should().HaveCount(3);
        resultado.Values.Should().OnlyContain(static banca => banca == null);
        await LeuUmaVezAsync(_apoio.Inscricao, outra);
    }

    private DistribuicaoDoRecursoDeChamada Distribuicao() => new(
        new BancasDoRecursoDaChamada(_apoio.Cenario.Convocacoes, new ConfiguracaoVigenteDoProcesso(_apoio.Cenario.Processos, _apoio.Cenario.LeitorDaChamada)),
        _apoio.Cenario.Formas, _apoio.Cenario.Aptidao);

    private async Task LeuUmaVezAsync(Guid primeira, Guid segunda)
    {
        await _apoio.Cenario.Convocacoes.Received(1).DasInscricoesAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 2 && ids.Contains(primeira) && ids.Contains(segunda)), Arg.Any<CancellationToken>());
        await _apoio.Cenario.Convocacoes.Received(1).DasInscricoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        await _apoio.Cenario.Convocacoes.DidNotReceive().DaInscricaoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Repetir a mensagem não cria outro encaminhamento nem lê a convocação de quem já tem banca")]
    public async Task Repetida_NaoDuplica()
    {
        _apoio.Convocar(_apoio.Chamada, _apoio.Habilitacao.Publicar());
        JulgamentoDeRecurso julgamento = _apoio.ComRecurso(_apoio.Habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);
        await _apoio.Cenario.EncaminharAsync(julgamento);
        _apoio.Cenario.Convocacoes.ClearReceivedCalls();

        await _apoio.Cenario.EncaminharAsync(julgamento);

        julgamento.Encaminhamentos.Should().ContainSingle();
        await _apoio.Cenario.Convocacoes.DidNotReceive().DasInscricoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        await _apoio.Cenario.Convocacoes.DidNotReceive().DaInscricaoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Sem a convocação na chamada do recurso, o julgamento aguarda sem erro")]
    public async Task SemConvocacao_Aguarda()
    {
        _apoio.Convocar(Guid.CreateVersion7(), _apoio.Habilitacao.Publicar());
        JulgamentoDeRecurso julgamento = _apoio.ComRecurso(_apoio.Habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);

        await _apoio.Cenario.EncaminharAsync(julgamento);

        julgamento.Encaminhamentos.Should().BeEmpty();
        _apoio.Motivos().Should().Equal("convocação não encontrada");
    }

    [Theory(DisplayName = "A única banca que atende só a recebe quando isso não depende de quem avaliou a pessoa nem do que ela comprova")]
    [InlineData(true, "LB_PPI")]
    [InlineData(false, "AC")]
    public async Task BancaUnicaQueNaoBasta_Aguarda(bool impede, string modalidadeAtendida)
    {
        _apoio.Convocar(_apoio.Chamada, _apoio.Habilitacao.Publicar(impede, modalidadeAtendida));
        JulgamentoDeRecurso julgamento = _apoio.ComRecurso(_apoio.Habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);

        await _apoio.Cenario.EncaminharAsync(julgamento);

        julgamento.Encaminhamentos.Should().BeEmpty();
        _apoio.Motivos().Should().Equal("nenhuma banca apta");
    }

    [Fact(DisplayName = "A única banca que atende só algumas categorias de candidato não recebe o recurso sem saber o que a pessoa comprova")]
    public async Task BancaUnicaDeUmaCategoria_Aguarda()
    {
        _apoio.Convocar(_apoio.Chamada, _apoio.Habilitacao.PublicarComAvaliadoraDeUmaCategoria());
        JulgamentoDeRecurso julgamento = _apoio.ComRecurso(LugarDaDecisao.DaFase(_apoio.Habilitacao.Fase), TipoMotivoDeDecisao.AnaliseDocumental);

        await _apoio.Cenario.EncaminharAsync(julgamento);

        julgamento.Encaminhamentos.Should().BeEmpty();
        _apoio.Motivos().Should().Equal("nenhuma banca apta");
    }

    [Fact(DisplayName = "A versão da convocação que não pode ser lida é erro, para a mensagem se repetir")]
    public async Task VersaoIlegivel_Falha()
    {
        _apoio.Convocar(_apoio.Chamada, _apoio.Habilitacao.Publicar());
        _apoio.Cenario.LeitorDaChamada.LeAVersao(Arg.Any<string>()).Returns(false);
        JulgamentoDeRecurso julgamento = _apoio.ComRecurso(_apoio.Habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);

        await _apoio.Cenario.Awaiting(cenario => cenario.EncaminharAsync(julgamento)).Should().ThrowAsync<InvalidOperationException>();

        julgamento.Encaminhamentos.Should().BeEmpty();
    }
}
