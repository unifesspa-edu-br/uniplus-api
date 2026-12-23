namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PreAnalise;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.MarcacoesDaConferencia;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConclusaoDaPreAnaliseTests
{
    private const string Formulario = "HABILITACAO";
    private const string NomeDaMae = "NOME_DA_MAE";

    private static readonly Guid Motivo = Guid.CreateVersion7();

    private readonly BancaDaEtapa _banca = BancaDePreAnaliseDeTeste.Criar();
    private readonly CenarioDoParecerDeTeste _cenario;
    private readonly IConvocacaoReader _convocacoes = Substitute.For<IConvocacaoReader>();
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly Guid _comprovanteDoFormulario = Guid.CreateVersion7();
    private readonly IComprovanteDaInscricaoRepository _enviosDepoisDaLeitura = Substitute.For<IComprovanteDaInscricaoRepository>();
    private ConclusaoDaPreAnalise? _gravada;

    public ConclusaoDaPreAnaliseTests()
    {
        _cenario = new(_banca);
        _cenario.Avaliacoes.When(avaliacoes => avaliacoes.AdicionarConclusao(Arg.Any<ConclusaoDaPreAnalise>()))
            .Do(chamada => _gravada = chamada.Arg<ConclusaoDaPreAnalise>());
        Cifrar();
    }

    [Fact]
    public async Task Concluir_PedidoEmFormularioAberto_GravaOPedidoEApagaORascunho()
    {
        PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddDays(5));

        PreAnaliseConcluidaDto concluida = (await ConcluirAsync(Pedido())).Value!;

        (concluida.Situacao, concluida.RegistradoEm).Should().Be(("CONCLUIDA", CenarioDoParecerDeTeste.Instante));
        concluida.PedidosNaoEntregues.Should().BeEmpty();
        _gravada!.Pedidos.Should().ContainSingle();
        _gravada.ComprovantesConferidos.Should().BeEquivalentTo([.. _cenario.ComprovantesLidos, _comprovanteDoFormulario]);
        _cenario.Avaliacao.SituacaoDaPreAnalise.Should().Be(SituacaoDaPreAnalise.Concluida);
        await _cenario.Rascunhos.Received(1).ApagarDaAvaliacaoAsync(_cenario.Avaliacao.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Concluir_PedidoDeFormularioComPrazoEncerrado_NaoOEntregaEInforma()
    {
        PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddHours(-1));

        PreAnaliseConcluidaDto concluida = (await ConcluirAsync(Pedido())).Value!;

        concluida.PedidosNaoEntregues.Should().Equal(new PedidoNaoEntregueDto(null, NomeDaMae, null, Formulario, "PRAZO_ENCERRADO"));
        _gravada!.Pedidos.Should().BeEmpty();
    }

    [Fact]
    public async Task Concluir_RascunhoSalvoPorOutraAba_RecusaSemGravar()
    {
        _cenario.Rascunhos.LerAsync(_cenario.Avaliacao.AtribuicaoVigenteId!.Value, Arg.Any<CancellationToken>()).Returns(new RascunhoLido(
            RascunhoDaConferencia.Criar(Guid.CreateVersion7(), _cenario.Avaliacao, ConteudoCifradoDaConferencia.Reidratar([9]),
                CenarioDoParecerDeTeste.Instante), "3"));

        Result<PreAnaliseConcluidaDto> recusada = await ConcluirAsync(versaoDasMarcacoes: "2");

        recusada.Error!.Code.Should().Be(ConferenciaDaBancaErrorCodes.AlteradaEmOutraAba);
        _gravada.Should().BeNull();
    }

    [Fact]
    public async Task Concluir_CadastroJaConcluido_Recusa()
    {
        await ConcluirAsync();

        Result<PreAnaliseConcluidaDto> repetida = await ConcluirAsync();

        repetida.Errors.Select(static erro => erro.Error.Code).Should().Equal(PreAnaliseErrorCodes.JaConcluida);
    }

    [Fact]
    public async Task Concluir_PedidoSemMotivo_RecusaNoCampoSemGravar()
    {
        PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddDays(5));

        Result<PreAnaliseConcluidaDto> recusada = await ConcluirAsync(Pedido() with { MotivoId = null });

        recusada.Errors.Should().ContainSingle().Which.Field.Should().Be("pedidos[0].motivoId");
        _gravada.Should().BeNull();
    }

    [Fact]
    public async Task Concluir_ConflitoAoSalvar_DevolveAPrecondicaoEDescartaOQueNaoSalvou()
    {
        _cenario.Unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new DbUpdateConcurrencyException("xmin"));

        Result<PreAnaliseConcluidaDto> recusada = await ConcluirAsync();

        recusada.Error!.Code.Should().Be(AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou);
        _cenario.Unidade.Received(1).DescartarAlteracoesNaoSalvas();
        await _cenario.Rascunhos.DidNotReceiveWithAnyArgs().ApagarDaAvaliacaoAsync(default, default);
    }

    private static PedidoInformado Pedido() => new(new(null, NomeDaMae, null), Motivo, "Nome incompleto.");

    private Task<Result<PreAnaliseConcluidaDto>> ConcluirAsync(params PedidoInformado[] pedidos) => ConcluirAsync(null, pedidos);

    private Task<Result<PreAnaliseConcluidaDto>> ConcluirAsync(string? versaoDasMarcacoes, params PedidoInformado[] pedidos) =>
        Servico().ConcluirAsync(new ConcluirPreAnaliseCommand(_cenario.Encaminhamento.ProcessoSeletivoId, _cenario.Ato,
            _cenario.Avaliacao.Id, PrecondicaoIfMatch.DeTags([_cenario.ETag]), versaoDasMarcacoes, new([], pedidos, null)),
            Lido(), CancellationToken.None);

    private void Cifrar()
    {
        _cenario.Cifrador.CifrarAsync(Arg.Any<ConteudoDasMarcacoes>(), Arg.Any<CancellationToken>())
            .Returns(ConteudoCifradoDasMarcacoes.Reidratar([3]));
        _cenario.Cifrador.CifrarAsync(Arg.Any<ConteudoDoItemDoPedido>(), Arg.Any<CancellationToken>())
            .Returns(ConteudoCifradoDoParecer.Reidratar([4]));
        _cenario.Cifrador.ResumirAsync(default, default, default).ReturnsForAnyArgs([5]);
        _cenario.Cifrador.CifrarAsync(Arg.Any<ConteudoDoRascunho>(), Arg.Any<CancellationToken>())
            .Returns(ConteudoCifradoDaConferencia.Reidratar([9]));
    }

    // A convocação da pessoa pede um só formulário, com o prazo que o teste escolhe.
    private void PublicarFormulario(DateTimeOffset fimDoPrazo)
    {
        Guid processoId = _cenario.Encaminhamento.ProcessoSeletivoId;
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(processoId);
        DivulgacaoDeTeste.ConfigurarVersao(_processos, _codecs, versao, BancaDePreAnaliseDeTeste.Configuracao(
            _banca, BancaDePreAnaliseDeTeste.DaFase, new FormularioPedidoDeTeste(Formulario, fimDoPrazo)));
        _convocacoes.DaInscricaoAsync(_cenario.Encaminhamento.InscricaoId, Arg.Any<CancellationToken>()).Returns(
            [new ConvocacaoView(_cenario.Encaminhamento.ConvocacaoId, _cenario.Encaminhamento.ChamadaId, _cenario.Encaminhamento.InscricaoId, 1,
                processoId, BancaDePreAnaliseDeTeste.FaseDaChamada, versao.Id,
                new PeriodoDeEnvioView(CenarioDoParecerDeTeste.Instante.AddDays(-5), CenarioDoParecerDeTeste.Instante.AddDays(5)),
                new GrupoDeVagasDeOrigemView(Guid.CreateVersion7(), "AC", "Ampla concorrência"))]);
    }

    // O cadastro lido antes dos bloqueios, da banca de pré-análise, com um dado declarado e sem lista de conferência.
    private CadastroLidoAntesDasTravas Lido()
    {
        ConteudoDoCadastro doParecer = _cenario.Lido().Conteudo;
        ConteudoDoCadastro conteudo = doParecer with
        {
            DadosDeclarados = [new SecaoDeclaradaDto(Formulario, "dados", null, [Dado()], [])],
            PreAnalise = new(_banca, [new MotivoParaDecidirDto(Motivo, doParecer.Motivos[0].Tipo, "M1", "Ilegível.", doParecer.Motivos[0].Sentido)]),
            Documentos = ComOEnvioDoFormulario(doParecer.Documentos),
        };
        DocumentosDoParecer documentos = new(_cenario.Itens, [], [], _cenario.ComprovantesLidos,
            new(null!, _cenario.Avaliacao, null!, conteudo));
        return new(_cenario.Avaliacao, _cenario.Encaminhamento, documentos, new EnviosVistos(_cenario.Encaminhamento.InscricaoId, 0));
    }

    private ItensDoCadastro ComOEnvioDoFormulario(ItensDoCadastro itens) => itens with
    {
        Lido = itens.Lido with { ComprovantesDosFormularios = new Dictionary<string, Guid> { [Formulario] = _comprovanteDoFormulario } },
    };

    private static DadoAnalisadoDto Dado() => new(NomeDaMae, "Nome da mãe", string.Empty,
        CodigoComRotulo<FormaDoValorDoItem>.De(Enum.GetValues<FormaDoValorDoItem>()[^1]),
        CodigoComRotulo<ExibicaoDoValorDoItem>.De(Enum.GetValues<ExibicaoDoValorDoItem>()[^1]), SemAcesso: false, Valor: null);

    private FormulariosDaBancaNaConvocacao Formularios() => new(_convocacoes, _processos, _codecs);

    [Fact]
    public async Task Reabrir_ComEnvioDepoisDaConclusao_GravaAReaberturaEORascunhoDaConclusao()
    {
        PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddDays(5));
        await ConcluirAsync(Pedido());
        ConteudoDoRascunho? nascido = null;
        _cenario.Cifrador.CifrarAsync(Arg.Do<ConteudoDoRascunho>(conteudo => nascido = conteudo), Arg.Any<CancellationToken>())
            .Returns(ConteudoCifradoDaConferencia.Reidratar([9]));

        PreAnaliseReabertaDto reaberta = (await ReabrirAsync(EnvioDepoisDaConclusao())).Value!;

        (reaberta.Situacao, reaberta.RegistradoEm).Should().Be(("EM_ANALISE", CenarioDoParecerDeTeste.Instante));
        _cenario.Avaliacao.SituacaoDaPreAnalise.Should().Be(SituacaoDaPreAnalise.Reaberta);
        _cenario.Avaliacoes.Received(1).AdicionarReabertura(Arg.Is<ReaberturaDaPreAnalise>(r => r.ConclusaoId == _gravada!.Id));
        _cenario.Rascunhos.Received(1).Adicionar(Arg.Is<RascunhoDaConferencia>(r => r.Id == nascido!.RascunhoId));
        nascido!.Pedidos.Should().BeEmpty();
    }

    [Fact]
    public async Task Concluir_DeNovoItemAindaNaoCorrigido_RecusaOPedidoRepetido()
    {
        PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddDays(5));
        await ConcluirAsync(Pedido());
        _cenario.Avaliacoes.ListarConclusoesDaConvocacaoAsync(default, default, default)
            .ReturnsForAnyArgs([new ConclusaoDaConvocacao(_gravada!, _banca.Id)]);
        await ReabrirAsync(EnvioDepoisDaConclusao());

        Result<PreAnaliseConcluidaDto> repetida = await ConcluirAsync(Pedido());

        repetida.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(PedidoDeReenvioErrorCodes.JaRegistrado);
    }

    [Fact]
    public async Task Reabrir_SemEnvioNovoEComOPrazoEncerrado_RecusaPelosDois()
    {
        PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddHours(-1));
        await ConcluirAsync();

        Result<PreAnaliseReabertaDto> recusada = await ReabrirAsync();

        recusada.Errors.Select(static erro => erro.Error.Code)
            .Should().Equal(PreAnaliseErrorCodes.SemReenvioParaRever, PreAnaliseErrorCodes.PrazoEncerrado);
        _cenario.Avaliacoes.DidNotReceiveWithAnyArgs().AdicionarReabertura(default!);
    }

    [Fact]
    public async Task Reabrir_BancaEncerradaDuranteAEspera_RecusaSoPeloEncerramento()
    {
        PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddDays(5));
        await ConcluirAsync();
        DuranteAEspera(_cenario.EncerrarABanca);

        Result<PreAnaliseReabertaDto> recusada = await ReabrirAsync(EnvioDepoisDaConclusao());

        recusada.Errors.Select(static erro => erro.Error.Code).Should().Equal(CadastroDaBancaErrorCodes.BancaEncerrada);
        _cenario.Avaliacoes.DidNotReceiveWithAnyArgs().AdicionarReabertura(default!);
    }

    [Fact]
    public async Task Reabrir_PreAnaliseNaoConcluida_RecusaSoPorIsso()
    {
        PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddDays(5));

        Result<PreAnaliseReabertaDto> recusada = await ReabrirAsync();

        recusada.Errors.Select(static erro => erro.Error.Code).Should().Equal(PreAnaliseErrorCodes.NaoConcluida);
    }

    [Fact]
    public async Task Reabrir_EnvioProrrogadoDuranteAEspera_ReabrePeloPrazoNovo()
    {
        PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddHours(-1));
        await ConcluirAsync();
        DuranteAEspera(() => PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddDays(5)));

        Result<PreAnaliseReabertaDto> reaberta = await ReabrirAsync(EnvioDepoisDaConclusao());

        reaberta.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Reabrir_EnvioConfirmadoDuranteAEspera_PedeParaLerDeNovoSemDizerQueNaoHouveEnvio()
    {
        PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddDays(5));
        await ConcluirAsync();
        List<ComprovanteInscricao> emitidos = [];
        DuranteAEspera(() =>
        {
            emitidos.Add(EnvioDepoisDaConclusao());
            _enviosDepoisDaLeitura.ObterEmissoesAsync(default!, default)
                .ReturnsForAnyArgs([new EmissaoDoComprovante(_cenario.Encaminhamento.InscricaoId, CenarioDoParecerDeTeste.Instante)]);
        });

        Result<PreAnaliseReabertaDto> recusada = await ReabrirAsync(emitidos);

        recusada.Errors.Select(static erro => erro.Error.Code).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou);
        _cenario.Avaliacoes.DidNotReceiveWithAnyArgs().AdicionarReabertura(default!);
    }

    [Fact]
    public async Task Reabrir_NovaConclusaoDuranteAEspera_RecusaSemGravar()
    {
        PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddDays(5));
        await ConcluirAsync();
        DuranteAEspera(() => _cenario.Avaliacoes.ObterVersaoDaLinha(_cenario.Avaliacao).Returns(CenarioDoParecerDeTeste.VersaoDaLinha + 1));

        Result<PreAnaliseReabertaDto> recusada = await ReabrirAsync(EnvioDepoisDaConclusao());

        recusada.Errors.Select(static erro => erro.Error.Code).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou);
        _cenario.Avaliacoes.DidNotReceiveWithAnyArgs().AdicionarReabertura(default!);
    }

    private void DuranteAEspera(Action acao) => _cenario.Processos
        .When(static processos => processos.TravarParaLeituraAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())).Do(_ => acao());

    private Task<Result<PreAnaliseReabertaDto>> ReabrirAsync(params ComprovanteInscricao[] emitidos) =>
        ReabrirAsync((IReadOnlyList<ComprovanteInscricao>)emitidos);

    private Task<Result<PreAnaliseReabertaDto>> ReabrirAsync(IReadOnlyList<ComprovanteInscricao> emitidos)
    {
        _cenario.Avaliacoes.ObterUltimaConclusaoAsync(_cenario.Avaliacao.Id, Arg.Any<CancellationToken>()).Returns(_gravada);
        _cenario.Cifrador.DecifrarMarcacoesAsync(default, default!, default)
            .ReturnsForAnyArgs(chamada => new ConteudoDasMarcacoes(chamada.Arg<Guid>(), EscolhaDaListaId: null, []));
        IComprovanteDaInscricaoRepository comprovantes = Substitute.For<IComprovanteDaInscricaoRepository>();
        comprovantes.ListarDaInscricaoAsync(default, default).ReturnsForAnyArgs(_ => [.. emitidos]);
        return Reabertura(comprovantes).ReabrirAsync(new ReabrirPreAnaliseCommand(_cenario.Encaminhamento.ProcessoSeletivoId,
            _cenario.Ato, _cenario.Avaliacao.Id, PrecondicaoIfMatch.DeTags([_cenario.ETag])), Lido(), CancellationToken.None);
    }

    private ComprovanteInscricao EnvioDepoisDaConclusao() => ComprovanteInscricao.EmitirDaConvocacao(
        _cenario.Encaminhamento.InscricaoId, "000123", CenarioDoParecerDeTeste.Instante.AddMinutes(1),
        PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), new Dictionary<string, JsonElement>(),
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []),
        new Dictionary<string, JsonElement>(), [],
        new(_cenario.Encaminhamento.ConvocacaoId, Formulario, Guid.CreateVersion7(), new("AC", "Ampla concorrência"), null));

    private ReaberturaDaPreAnaliseDoCadastro Reabertura(IComprovanteDaInscricaoRepository comprovantes) => new(
        new PreparoDaReaberturaDaPreAnalise(_cenario.Avaliacoes, _cenario.Cifrador, Formularios(), comprovantes, _cenario.Cadastros),
        _cenario.ConferenciaDeMarcacao(),
        new GravacaoDaReaberturaDaPreAnalise(_cenario.Avaliacoes, _cenario.Rascunhos, _cenario.Unidade),
        new EnviosDaInscricao(_enviosDepoisDaLeitura),
        new TravasDoCadastro(_cenario.Processos, Substitute.For<IComposicaoDaBancaRepository>(), _cenario.Designacoes,
            _cenario.Avaliacoes),
        Autoria(), _cenario.Avaliacoes);

    private static AutoriaDoAto Autoria()
    {
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.Issuer.Returns(CenarioDoParecerDeTeste.Pessoa.Emissor);
        usuario.UserId.Returns(CenarioDoParecerDeTeste.Pessoa.ContaId);
        return new(usuario, DivulgacaoDeTeste.Relogio);
    }

    private static IPreenchimentoDaConvocacaoRepository Preenchimentos()
    {
        IPreenchimentoDaConvocacaoRepository preenchimentos = Substitute.For<IPreenchimentoDaConvocacaoRepository>();
        preenchimentos.ObterConteudoAsync(default, default!, default, default).ReturnsForAnyArgs(
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null),
                new Dictionary<string, JsonElement> { [NomeDaMae] = JsonSerializer.SerializeToElement("Ana") },
                new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []));
        return preenchimentos;
    }

    private ConclusaoDaPreAnaliseDoCadastro Servico()
    {
        PreparoDaConclusaoDaPreAnalise preparo = new(
            new ContextoDosPedidosDoCadastro(Formularios(), new PedidosEntreguesDaConvocacao(_cenario.Avaliacoes,
                Substitute.For<IComprovanteDaInscricaoRepository>(), new(Preenchimentos(), _cenario.Cifrador))),
            _cenario.Cifrador, Preenchimentos());
        return new(_cenario.ConferenciaDeMarcacao(), preparo,
            new GravacaoDaConclusaoDaPreAnalise(_cenario.Avaliacoes, _cenario.Rascunhos, _cenario.Unidade),
            new EnviosDaInscricao(Substitute.For<IComprovanteDaInscricaoRepository>()),
            new TravasDoCadastro(_cenario.Processos, Substitute.For<IComposicaoDaBancaRepository>(), _cenario.Designacoes,
                _cenario.Avaliacoes),
            Autoria(), _cenario.Avaliacoes);
    }
}
