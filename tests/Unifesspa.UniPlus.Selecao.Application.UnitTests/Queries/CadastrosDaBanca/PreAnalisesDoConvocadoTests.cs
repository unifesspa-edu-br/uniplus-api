namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>As pré-análises da pessoa convocada, vistas por quem conduz a banca de análise. Dados fictícios.</summary>
public sealed class PreAnalisesDoConvocadoTests
{
    private static readonly DateTimeOffset Instante = CenarioDaConsultaDosCadastros.Instante;
    private static readonly PessoaDaBanca PreAnalista = new("emissor-de-teste", "pre-analista");

    private CenarioDaConsultaDosCadastros _cenario = new(PermissaoSelecao.AvaliacoesConduzir);
    private readonly BancaDaEtapa _preBanca = BancasDaChamadaDeTeste.Banca(
        "banca_da_pre_analise", TipoDeBanca.PreAnaliseDocumental, PapelDaBanca.ConfereEPedeReenvio);
    private readonly List<CadastroRecebido> _daConvocacao = [];
    private BancaDaEtapa[] _preBancas = [];

    [Fact]
    public async Task Listar_PreAnaliseConcluida_TrazOFormularioAbertoSemImpedimento()
    {
        CadastroRecebido daAnalise = Preparar();
        (AvaliacaoDaConvocacao preAnalise, ConclusaoDaPreAnalise conclusao) = PreAnaliseConcluida(daAnalise);

        Result<IReadOnlyList<PreAnaliseDoConvocadoDto>> lista = await ListarAsync(daAnalise);

        PreAnaliseDoConvocadoDto item = lista.Value!.Should().ContainSingle().Subject;
        (item.PreAnaliseId, item.ETag, item.PodeDevolver, item.Situacao, item.ConcluidaEm).Should().Be((preAnalise.Id,
            RevisaoDoCadastro.ETagDe(CenarioDaConsultaDosCadastros.VersaoDaLinha, [], null), true, "CONCLUIDA", conclusao.ConcluidaEm));
        item.ImpedimentosDaDevolucao.Should().BeEmpty();
        item.Formularios.Select(static formulario => (formulario.FormularioCodigo, formulario.FimDoPrazo, formulario.PrazoEncerrado))
            .Should().Equal(("HABILITACAO", (DateTimeOffset?)Instante.AddDays(3), false));
    }

    [Fact]
    public async Task Listar_DuasBancasNaMesmaEtapaSemNomeDaUnidade_TrazemNomesDiferentes()
    {
        BancaDaEtapa outra = BancasDaChamadaDeTeste.Banca(
            "outra_pre_analise", TipoDeBanca.PreAnaliseDocumental, PapelDaBanca.ConfereEPedeReenvio);
        CadastroRecebido daAnalise = Preparar(outraPreBanca: outra);
        (AvaliacaoDaConvocacao primeira, _) = PreAnaliseConcluida(daAnalise);
        (AvaliacaoDaConvocacao segunda, _) = PreAnaliseConcluida(daAnalise, outra);

        Result<IReadOnlyList<PreAnaliseDoConvocadoDto>> lista = await ListarAsync(daAnalise);

        lista.Value!.Select(static item => (item.PreAnaliseId, item.BancaNome)).Should().Equal(
            (primeira.Id, "Banca de pré-análise documental 1"), (segunda.Id, "Banca de pré-análise documental 2"));
    }

    [Fact]
    public async Task Listar_BancaComNomeDadoPelaUnidade_TrazEsseNome()
    {
        CadastroRecebido daAnalise = Preparar();
        _ = PreAnaliseConcluida(daAnalise);
        _cenario.Processo.Processos.ListarBancasNoCadastroDaUnidadeAsync(_cenario.Processo.ProcessoId, Arg.Any<CancellationToken>())
            .Returns([new BancaNoCadastroDaUnidade(_preBanca.Id, null, "Banca do campus")]);

        Result<IReadOnlyList<PreAnaliseDoConvocadoDto>> lista = await ListarAsync(daAnalise);

        lista.Value!.Single().BancaNome.Should().Be("Banca do campus");
    }

    [Fact]
    public async Task Listar_BancaEncerrada_TrazSoEssaRecusa()
    {
        CadastroRecebido daAnalise = Preparar();
        _ = PreAnaliseConcluida(daAnalise);
        _cenario.EncerrarABanca();

        Result<IReadOnlyList<PreAnaliseDoConvocadoDto>> lista = await ListarAsync(daAnalise);

        lista.Value!.Single().ImpedimentosDaDevolucao.Select(static impedimento => impedimento.Codigo)
            .Should().Equal(CadastroDaBancaErrorCodes.BancaEncerrada);
    }

    [Fact]
    public async Task Listar_BancaSemPreAnaliseLigada_DevolveListaVazia()
    {
        CadastroRecebido daAnalise = Preparar(ligada: false);

        Result<IReadOnlyList<PreAnaliseDoConvocadoDto>> lista = await ListarAsync(daAnalise);

        lista.Value.Should().BeEmpty();
    }

    [Fact]
    public async Task Listar_QuemNaoConduzABanca_Recusa()
    {
        _cenario = new(PermissaoSelecao.AvaliacoesAvaliar);
        CadastroRecebido daAnalise = Preparar();

        Result<IReadOnlyList<PreAnaliseDoConvocadoDto>> lista = await ListarAsync(daAnalise);

        lista.Errors.Select(static erro => erro.Error.Code).Should().Equal(AtoDaBancaErrorCodes.DesignacaoMudou);
        await _cenario.Reader.DidNotReceiveWithAnyArgs().ListarDaConvocacaoAsync(default, default!, default);
    }

    [Fact]
    public async Task Devolver_PreAnaliseQueNaoEDaConvocacao_NaoEncontra()
    {
        CadastroRecebido daAnalise = Preparar();
        _ = PreAnaliseConcluida(daAnalise);

        Result<PreAnaliseDevolvidaDto> recusada = await DevolverAsync(daAnalise, Guid.CreateVersion7());

        recusada.Errors.Select(static erro => erro.Error.Code).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.NaoEncontrada);
    }

    [Fact]
    public async Task Devolver_PreAnaliseDaConvocacao_Devolve()
    {
        CadastroRecebido daAnalise = Preparar();
        (AvaliacaoDaConvocacao preAnalise, _) = PreAnaliseConcluida(daAnalise);

        Result<PreAnaliseDevolvidaDto> devolvida = await DevolverAsync(daAnalise, preAnalise.Id);

        devolvida.Value!.PreAnaliseId.Should().Be(preAnalise.Id);
        preAnalise.SituacaoDaPreAnalise.Should().BeNull();
    }

    private CadastroRecebido Preparar(bool ligada = true, BancaDaEtapa? outraPreBanca = null)
    {
        _preBancas = outraPreBanca is null ? [_preBanca] : [_preBanca, outraPreBanca];
        EtapaProcesso conferencia = BancasDaChamadaDeTeste.PreAnalise(
            2, new(BancasDaChamadaDeTeste.ChaveDaFase.Valor, null, null), _preBancas);
        if (ligada) EtapasComPreAnaliseDeTeste.LigarAPreAnalise(_cenario.Etapa, conferencia);
        _cenario.OutrasEtapas.Add(conferencia);
        _cenario.Designacao = DesignacaoNaBanca.Criar(_cenario.Banca.Id, CenarioDaConsultaDosCadastros.Pessoa,
            TitularidadeNaBanca.Titular, FuncaoNaBanca.Presidencia, Instante);
        CadastroRecebido daAnalise = _cenario.Receber(_cenario.Publicar());
        _cenario.ReabrirOEnvio(daAnalise);
        return daAnalise;
    }

    private (AvaliacaoDaConvocacao PreAnalise, ConclusaoDaPreAnalise Conclusao) PreAnaliseConcluida(
        CadastroRecebido daAnalise, BancaDaEtapa? preBanca = null)
    {
        BancaDaEtapa banca = preBanca ?? _preBanca;
        EncaminhamentoDaConvocacao analise = daAnalise.Encaminhamento;
        EncaminhamentoDaConvocacao encaminhamento = NaPreAnalise(analise, banca);
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(
            banca.Id, PreAnalista, TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Instante);
        AvaliacaoDaConvocacao preAnalise = AvaliacaoDaConvocacao.Do(encaminhamento);
        preAnalise.Assumir(designacao, Instante);
        ConclusaoDaPreAnalise conclusao = BancaDePreAnaliseDeTeste.Concluir(preAnalise, designacao, Instante);
        EntregarNaConsulta(new(preAnalise, encaminhamento) { VersaoDaAvaliacao = CenarioDaConsultaDosCadastros.VersaoDaLinha });
        _cenario.Avaliacoes.ObterUltimaConclusaoAsync(preAnalise.Id, Arg.Any<CancellationToken>()).Returns(conclusao);
        _cenario.Designacoes.ObterEmExercicioAsync(banca.Id, PreAnalista, Instante, Arg.Any<CancellationToken>()).Returns(designacao);
        PrepararADevolucao(preAnalise, encaminhamento, conclusao);
        return (preAnalise, conclusao);
    }

    private void EntregarNaConsulta(CadastroRecebido preAnalise)
    {
        _daConvocacao.Add(preAnalise);
        Guid[] ligadas = [.. _preBancas.Select(static ligada => ligada.Id).Order()];
        _cenario.Reader.ListarDaConvocacaoAsync(preAnalise.Encaminhamento.ConvocacaoId,
                Arg.Is<IReadOnlyCollection<Guid>>(bancas => bancas.Order().SequenceEqual(ligadas)), Arg.Any<CancellationToken>())
            .Returns(_daConvocacao);
    }

    private static EncaminhamentoDaConvocacao NaPreAnalise(
        EncaminhamentoDaConvocacao analise, BancaDaEtapa banca) => EncaminhamentoDaConvocacao.Criar(
        new(analise.ChamadaId, NumeroDaChamada.Criar(CenarioDaConsultaDosCadastros.NumeroDaChamadaRecebida).Value!,
            analise.ProcessoSeletivoId, analise.VersaoConfiguracaoId),
        new(analise.ConvocacaoId, analise.InscricaoId, "LB_PPI"), banca.Id, banca.Id, Instante);

    // O que a devolução relê depois dos bloqueios e o que ela decifra e cifra antes deles.
    private void PrepararADevolucao(
        AvaliacaoDaConvocacao preAnalise, EncaminhamentoDaConvocacao encaminhamento, ConclusaoDaPreAnalise conclusao)
    {
        _cenario.Avaliacoes.ObterNaBancaAsync(preAnalise.Id, encaminhamento.BancaId, Arg.Any<CancellationToken>()).Returns(new CadastroNaBanca(
            preAnalise, encaminhamento.VersaoConfiguracaoId, encaminhamento.ChamadaId, encaminhamento.ConvocacaoId,
            encaminhamento.InscricaoId));
        _cenario.Avaliacoes.ObterVersaoDaLinha(preAnalise).Returns(CenarioDaConsultaDosCadastros.VersaoDaLinha);
        _cenario.Cifrador.CifrarAsync(Arg.Any<ConteudoDaDevolucao>(), Arg.Any<CancellationToken>())
            .Returns(TextoSensivelCifrado.Reidratar([9]));
        _cenario.Cifrador.DecifrarMarcacoesAsync(conclusao.Id, conclusao.Marcacoes, Arg.Any<CancellationToken>())
            .Returns(new ConteudoDasMarcacoes(conclusao.Id, null, []));
        _cenario.Cifrador.CifrarAsync(Arg.Any<ConteudoDoRascunho>(), Arg.Any<CancellationToken>())
            .Returns(ConteudoCifradoDaConferencia.Reidratar([9]));
    }

    private Task<Result<IReadOnlyList<PreAnaliseDoConvocadoDto>>> ListarAsync(CadastroRecebido daAnalise) =>
        ListarPreAnalisesDoConvocadoQueryHandler.Handle(
            new(_cenario.Processo.ProcessoId, _cenario.Ato, daAnalise.Avaliacao.Id), _cenario.ConsultaDasPreAnalises(), CancellationToken.None);

    private Task<Result<PreAnaliseDevolvidaDto>> DevolverAsync(CadastroRecebido daAnalise, Guid preAnalise)
    {
        DevolucaoDaPreAnalise devolucao = new(
            new(new(_cenario.Cifrador), _cenario.Avaliacoes, new(_cenario.Cifrador)),
            new TravasDoCadastro(_cenario.Processo.Processos, Substitute.For<IComposicaoDaBancaRepository>(), _cenario.Designacoes,
                _cenario.Avaliacoes),
            _cenario.Verificador, _cenario.ConferenciaDaDevolucaoDaPreAnalise(),
            new(_cenario.Avaliacoes, _cenario.Rascunhos, Substitute.For<IUnitOfWork>()), _cenario.Avaliacoes, _cenario.Autoria());
        return DevolverPreAnaliseCommandHandler.Handle(new(_cenario.Processo.ProcessoId, _cenario.Ato, daAnalise.Avaliacao.Id, preAnalise,
            PrecondicaoIfMatch.DeTags([RevisaoDoCadastro.ETagDe(CenarioDaConsultaDosCadastros.VersaoDaLinha, [], null)]),
            "Motivo de teste."), _cenario.PreAnalisesDaConvocacao(), devolucao, CancellationToken.None);
    }
}
