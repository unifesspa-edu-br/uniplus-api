namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.MarcacoesDaConferencia;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.MarcacoesDaConferencia;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.ListaDeConferenciaDaAnalise;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class MarcacoesDaConferenciaTests
{
    private const string Legivel = "arquivo_legivel";
    private const string Assinado = "documento_assinado";

    private readonly CenarioDoParecerDeTeste _cenario = new();
    private readonly EscolhasDeListaEmMemoria _escolhas = new([]);
    private Guid? _listaLida;
    private ConteudoDoRascunho _salvo = new(Guid.CreateVersion7(), EscolhaDaListaId: null, []);

    [Fact]
    public async Task Gravar_PrimeiraMarcacao_SalvaERespondeComAVersaoEOQueFalta()
    {
        _cenario.Rascunhos.VersaoDe(Arg.Any<RascunhoDaConferencia>()).Returns("1");

        RascunhoGravadoDto gravadas = (await GravarAsync(null, new MarcacaoInformada(Legivel, "ATENDIDO"))).Value!;

        (gravadas.VersaoDasMarcacoes, gravadas.GravadoEm).Should().Be(("1", CenarioDoParecerDeTeste.Instante));
        gravadas.ItensSemMarcacao.Should().Equal(Assinado);
        _cenario.Rascunhos.Received(1).Adicionar(Arg.Is<RascunhoDaConferencia>(novo => novo.AvaliacaoId == _cenario.Avaliacao.Id));
    }

    [Fact]
    public async Task Gravar_MudancaComVersaoAntiga_RecusaSemSalvar()
    {
        Salvar("2", new MarcacaoDoRascunho(Legivel, RespostaDaConferencia.Atendido, CenarioDoParecerDeTeste.Instante, [Guid.CreateVersion7()]));

        Result<RascunhoGravadoDto> recusada = await GravarAsync("1", new MarcacaoInformada(Legivel, "NAO_ATENDIDO"));

        recusada.Error!.Code.Should().Be(ConferenciaDaBancaErrorCodes.AlteradaEmOutraAba);
        await _cenario.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Gravar_RepeticaoDoQueEstaSalvo_RespondeSemSalvarMesmoComVersaoAntiga()
    {
        Salvar("2", new MarcacaoDoRascunho(Legivel, RespostaDaConferencia.Atendido, CenarioDoParecerDeTeste.Instante, [Guid.CreateVersion7()]));

        RascunhoGravadoDto gravadas = (await GravarAsync("1", new MarcacaoInformada(Legivel, "ATENDIDO"))).Value!;

        gravadas.VersaoDasMarcacoes.Should().Be("2");
        await _cenario.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Gravar_OutraGravacaoEntreALeituraEOBloqueio_Recusa()
    {
        Salvar("1", new MarcacaoDoRascunho(Legivel, RespostaDaConferencia.Atendido, CenarioDoParecerDeTeste.Instante, [Guid.CreateVersion7()]));
        _cenario.Rascunhos.VersaoDe(Arg.Any<RascunhoDaConferencia>()).Returns("2");

        Result<RascunhoGravadoDto> recusada = await GravarAsync("2", new MarcacaoInformada(Assinado, "ATENDIDO"));

        recusada.Error!.Code.Should().Be(ConferenciaDaBancaErrorCodes.AlteradaEmOutraAba);
    }

    [Fact]
    public async Task Gravar_ItemQueNaoValeParaOCadastro_RecusaNoCampo()
    {
        Result<RascunhoGravadoDto> recusada = await GravarAsync(null, new MarcacaoInformada("laudo_presente", "ATENDIDO"));

        recusada.Errors.Should().ContainSingle().Which.Field.Should().Be("marcacoes[0].chave");
    }

    [Fact]
    public async Task Gravar_AbaDesatualizadaComItemEstranho_RecusaPelaAbaAntesDoConteudo()
    {
        Salvar("2", new MarcacaoDoRascunho(Legivel, RespostaDaConferencia.Atendido, CenarioDoParecerDeTeste.Instante, [Guid.CreateVersion7()]));

        Result<RascunhoGravadoDto> recusada = await GravarAsync("1", new MarcacaoInformada("laudo_presente", "ATENDIDO"));

        recusada.Error!.Code.Should().Be(ConferenciaDaBancaErrorCodes.AlteradaEmOutraAba);
    }

    [Fact]
    public async Task Gravar_CadastroPassadoAOutraPessoa_RecusaPelaSituacao()
    {
        _cenario.EntregarAOutraPessoa();

        Result<RascunhoGravadoDto> recusada = await GravarAsync(null, new MarcacaoInformada(Legivel, "ATENDIDO"));

        recusada.Errors.Select(static erro => erro.Error.Code).Should().Contain(AvaliacaoDaConvocacaoErrorCodes.NaoAtribuidaAVoce);
    }

    [Fact]
    public async Task Gravar_NaAnaliseComResultadoPublicado_Recusa()
    {
        _cenario.PublicarResultado();

        Result<RascunhoGravadoDto> recusada = await GravarAsync(null, new MarcacaoInformada(Legivel, "ATENDIDO"));

        recusada.Errors.Select(static erro => erro.Error.Code).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.ResultadoPublicado);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Conferir_NaPreAnaliseComResultadoPublicado_LiberaPeloPapelNaVersaoDaChamada(bool retificada)
    {
        CenarioDoParecerDeTeste cenario = NaPreAnalise();
        if (retificada)
        {
            cenario.RetificarAVigente(BancaQueAvaliaCadastrosDeTeste.Configuracao(BancaQueAvaliaCadastrosDeTeste.Criar()));
        }

        (await cenario.ConferenciaDeMarcacao().ConferirAsync(cenario.Pedido(), cenario.Relido(), CenarioDoParecerDeTeste.Pessoa,
            CenarioDoParecerDeTeste.Instante, CancellationToken.None)).IsSuccess.Should().BeTrue();

        await cenario.Atos.DidNotReceiveWithAnyArgs().ListarDoProcessoAsync(default, default);
    }

    [Fact]
    public async Task Encontrar_NaPreAnalise_SoPeloCriterioQueAAceita()
    {
        CenarioDoParecerDeTeste cenario = NaPreAnalise();

        (await cenario.ConferirAsync()).Error!.Code.Should().Be(AvaliacaoDaConvocacaoErrorCodes.NaoEncontrada);
        (await EncontrarAsync(cenario, BancaQueAnalisaCadastros.QueDistribui)).Should().BeNull();
        CadastroEncontrado encontrado = (await EncontrarAsync(cenario, BancaEmQueSeAssumeCadastro.Buscar))!;

        (encontrado.Avaliacao, encontrado.Banca.Id).Should().Be((cenario.Avaliacao, cenario.Ato.Vinculos.BancaId));
    }

    [Fact]
    public async Task Gravar_SobreParecerDaMesmaAtribuicao_MantemAsRespostasDoParecer()
    {
        ParecerPreparado preparado = (await _cenario.PrepararAsync()).Value!;
        ParecerDaBanca parecer = _cenario.Avaliacao
            .Concluir(_cenario.Designacao, preparado.Conferido, preparado.Cifrado, _cenario.ComprovantesLidos, null, CenarioDoParecerDeTeste.Instante).Value!;
        _cenario.Avaliacoes.ObterUltimoParecerAsync(_cenario.Avaliacao.Id, Arg.Any<CancellationToken>()).Returns(parecer);
        _cenario.Cifrador.DecifrarMarcacoesAsync(default, default!, default)
            .ReturnsForAnyArgs(new ConteudoDasMarcacoes(parecer.Id, EscolhaDaListaId: null, [new(Legivel, RespostaDaConferencia.Atendido)]));

        RascunhoGravadoDto gravadas = (await GravarAsync(null, new MarcacaoInformada(Assinado, "NAO_ATENDIDO"))).Value!;

        gravadas.ItensSemMarcacao.Should().BeEmpty();
    }

    [Fact(DisplayName = "Depois da troca da lista, só se conserva a resposta do item que continua com a mesma chave e o mesmo texto")]
    public async Task Gravar_ListaTrocadaDepoisDaMarcacao_MantemSoOItemIgual()
    {
        EscolhaDaListaDeConferencia anterior = Escolher((Legivel, "Arquivo legível"), (Assinado, "Assinatura do documento"));
        EscolhaDaListaDeConferencia atual = Escolher((Legivel, "Arquivo legível"), (Assinado, "Documento assinado"));
        _cenario.EscolhaDaListaId = atual.Id;
        _listaLida = anterior.Id;
        Salvar("1", Atendida(Legivel), Atendida(Assinado));

        RascunhoGravadoDto gravadas = (await GravarAsync("1", new MarcacaoInformada(Legivel, "NAO_ATENDIDO"))).Value!;

        gravadas.ItensSemMarcacao.Should().Equal(Assinado);
        await _cenario.Cifrador.Received(1).CifrarAsync(
            Arg.Is<ConteudoDoRascunho>(gravado => gravado.EscolhaDaListaId == atual.Id && gravado.Marcacoes.Count == 1), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ParecerRegistrado_ApagaOsRascunhosDoCadastro()
    {
        ParecerPreparado preparado = (await _cenario.PrepararAsync()).Value!;

        await _cenario.GravarAsync(preparado);

        await _cenario.Rascunhos.Received(1).ApagarDaAvaliacaoAsync(_cenario.Avaliacao.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Responder_EnvioDepoisDaMarcacao_AssinalaOItemEDeixaOsOutrosSemResposta()
    {
        DateTimeOffset marcadaEm = CenarioDoParecerDeTeste.Instante;
        MarcacoesSalvas salvas = new(new("1", marcadaEm),
            new(Guid.CreateVersion7(), null, [new(Legivel, RespostaDaConferencia.Atendido, marcadaEm, [Guid.CreateVersion7()])]));

        IReadOnlyList<ItemAConferirDto> itens = salvas.Responder(
            [new(Legivel, "Arquivo legível"), new(Assinado, "Documento assinado")], marcadaEm.AddMinutes(1));

        itens.Select(static item => (item.Resposta, item.MarcadaEm, item.AnteriorAoReenvio))
            .Should().Equal(("ATENDIDO", marcadaEm, true), (null, null, false));
    }

    private static CenarioDoParecerDeTeste NaPreAnalise()
    {
        CenarioDoParecerDeTeste cenario = new(BancaQueAvaliaCadastrosDeTeste.QueConfereEPedeReenvio());
        cenario.PublicarResultado();
        cenario.Atos.ClearReceivedCalls();
        return cenario;
    }

    private static Task<CadastroEncontrado?> EncontrarAsync(CenarioDoParecerDeTeste cenario, BancaDoCadastro daBanca) =>
        cenario.Busca().EncontrarAsync(cenario.Ato, cenario.Encaminhamento.ProcessoSeletivoId, cenario.Avaliacao.Id, daBanca, CancellationToken.None);

    private static MarcacaoDoRascunho Atendida(string chave) =>
        new(chave, RespostaDaConferencia.Atendido, CenarioDoParecerDeTeste.Instante, [Guid.CreateVersion7()]);

    private EscolhaDaListaDeConferencia Escolher(params (string Chave, string Texto)[] itens)
    {
        EscolhaDaListaDeConferencia escolha = EscolhaDaListaDeConferencia.Registrar(_cenario.Encaminhamento.ProcessoSeletivoId,
            _cenario.Encaminhamento.BancaId, _escolhas.Escolhas.LastOrDefault(),
            new ListaDeConferenciaCopiada(Guid.CreateVersion7(), "documentos", "Documentos",
                [.. itens.Select(static item => new ItemDaListaCopiado(BancasDaChamadaDeTeste.Chave(item.Chave), item.Texto))]),
            CenarioDoParecerDeTeste.Pessoa, CenarioDoParecerDeTeste.Instante);
        _escolhas.Adicionar(escolha);
        return escolha;
    }

    private void Salvar(string versao, params MarcacaoDoRascunho[] marcacoes)
    {
        _salvo = new(Guid.CreateVersion7(), _listaLida, marcacoes);
        RascunhoDaConferencia rascunho = RascunhoDaConferencia.Criar(_salvo.RascunhoId, _cenario.Avaliacao,
            ConteudoCifradoDaConferencia.Reidratar([9]), CenarioDoParecerDeTeste.Instante);
        _cenario.Rascunhos.LerAsync(_cenario.Avaliacao.AtribuicaoVigenteId!.Value, Arg.Any<CancellationToken>())
            .Returns(new RascunhoLido(rascunho, versao));
        _cenario.Rascunhos.ObterParaGravarAsync(_cenario.Avaliacao.AtribuicaoVigenteId!.Value, Arg.Any<CancellationToken>()).Returns(rascunho);
        _cenario.Rascunhos.VersaoDe(rascunho).Returns(versao);
    }

    // O cadastro lido antes dos bloqueios, com dois itens de conferência, e o pedido com a versão do cadastro em dia.
    private async Task<Result<RascunhoGravadoDto>> GravarAsync(string? versaoDasMarcacoes, params MarcacaoInformada[] marcacoes)
    {
        _cenario.Cifrador.CifrarAsync(Arg.Any<ConteudoDoRascunho>(), Arg.Any<CancellationToken>())
            .Returns(ConteudoCifradoDaConferencia.Reidratar([8]));
        _cenario.Cifrador.DecifrarRascunhoAsync(default, default!, default).ReturnsForAnyArgs(_ => _salvo);
        CadastroLidoAntesDasTravas lido = Lido();
        MarcacoesPreparadas preparadas = await new PreparoDasMarcacoes(
                _cenario.Rascunhos, _cenario.Avaliacoes, _cenario.Cifrador, new ItensDeConferenciaDoCadastro(null!, null!, null!, _escolhas),
                Contexto())
            .PrepararAsync(lido, marcacoes, AlteracoesDaPreAnalise.Nenhuma, CenarioDoParecerDeTeste.Instante, CancellationToken.None);
        GravarRascunhoDaConferenciaCommand pedido = new(_cenario.Encaminhamento.ProcessoSeletivoId, _cenario.Ato, _cenario.Avaliacao.Id,
            PrecondicaoIfMatch.DeTags([_cenario.ETag]), versaoDasMarcacoes, marcacoes);
        return await Gravacao().GravarAsync(pedido, lido, preparadas, CancellationToken.None);
    }

    // O cadastro do cenário é da banca de análise, que não pede reenvio: o contexto dos pedidos não chega a ler nada.
    private static ContextoDosPedidosDoCadastro Contexto() => new(
        new FormulariosDaBancaNaConvocacao(Substitute.For<IConvocacaoReader>(), Substitute.For<IProcessoSeletivoRepository>(),
            Substitute.For<IRegistroCodecsEnvelope>()),
        new PedidosEntreguesDaConvocacao(Substitute.For<IAvaliacoesDaConvocacaoRepository>(),
            Substitute.For<IComprovanteDaInscricaoRepository>(),
            new(Substitute.For<IPreenchimentoDaConvocacaoRepository>(), Substitute.For<ICifradorDoParecer>())));

    private CadastroLidoAntesDasTravas Lido()
    {
        DocumentosDoParecer documentos = _cenario.Documentos([new(Legivel, "Arquivo legível"), new(Assinado, "Documento assinado")]);
        return new(_cenario.Avaliacao, _cenario.Encaminhamento, documentos, new EnviosVistos(_cenario.Encaminhamento.InscricaoId, 0));
    }

    private GravacaoDasMarcacoes Gravacao()
    {
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.Issuer.Returns(CenarioDoParecerDeTeste.Pessoa.Emissor);
        usuario.UserId.Returns(CenarioDoParecerDeTeste.Pessoa.ContaId);
        TravasDoCadastro travas = new(_cenario.Processos, Substitute.For<IComposicaoDaBancaRepository>(), _cenario.Designacoes,
            _cenario.Avaliacoes);
        return new(travas, _cenario.ConferenciaDeMarcacao(), _cenario.Rascunhos,
            new EnviosDaInscricao(Substitute.For<IComprovanteDaInscricaoRepository>()),
            new AutoriaDoAto(usuario, DivulgacaoDeTeste.Relogio), _cenario.Unidade);
    }
}
