namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AnaliseDosCadastros;

using System.Text.Json;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.MarcacoesDaConferencia;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca.ConfiguracaoComConsultaAoInepDeTeste;

/// <summary>
/// Um cadastro fictício com um documento a decidir, nas mãos de quem avalia, com o envio já encerrado e o pedido de parecer em dia com
/// ele. Cada teste altera só a condição que quer conferir.
/// </summary>
internal sealed class CenarioDoParecerDeTeste
{
    internal const string Fase = "ANALISE";
    internal const uint VersaoDaLinha = 7;

    internal static readonly PessoaDaBanca Pessoa = new("emissor-de-teste", "avaliadora");
    internal static readonly DateTimeOffset Instante = DivulgacaoDeTeste.DentroDoPeriodo;

    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly Guid _processoId = Guid.CreateVersion7();
    private readonly Guid _motivoId = Guid.CreateVersion7();
    private readonly Guid _comprovanteDaInscricaoId = Guid.CreateVersion7();
    private readonly VersaoConfiguracao _versaoDaChamada;
    private readonly VersaoConfiguracao _versaoVigente;
    private readonly BancaDaEtapa _banca;
    private readonly ProdutoDaEtapa _produto = ProdutoDaEtapa.Criar(CenarioDosProdutosPrevistos.Materia, PapelDaPublicacaoPrevista.Definitivo);
    private readonly EtapaProcesso _etapa;
    private string _faseChave = string.Empty;

    internal CenarioDoParecerDeTeste(BancaDaEtapa? banca = null)
    {
        _banca = banca ?? BancaQueAvaliaCadastrosDeTeste.Criar();
        _etapa = Etapa("entrevista", "ENTREVISTA", notaDeOrigemNoEnem: false, Fase, [_banca]);
        FaseCronograma fase = FaseSemHomologacao(Fase, BancaDeHomologacao("banca_da_fase"));
        _versaoDaChamada = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(_processoId);
        _versaoVigente = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(_processoId);
        Ato = new(_versaoVigente.Id, new UnidadeDaFase(fase.Id, UnidadesDeTeste.Ceps.OrigemId), fase.TipoFaseOrigemId,
            VinculosDaBanca.From(fase.Id, _banca.Id, _etapa.Id, _versaoVigente.Id).Value!);
        Designacao = DesignacaoNaBanca.Criar(_banca.Id, Pessoa, TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Instante);
        Encaminhamento = EncaminharABanca();
        Avaliacao = AvaliacaoDaConvocacao.Do(Encaminhamento);
        Avaliacao.Assumir(Designacao, Instante);
        Itens = ItensDaAnaliseDeTeste.ComUmDocumento(_etapa.Id, Avaliacao.Id);
        _etapa.DefinirProdutos([_produto]);
        PrepararLeituras(fase);
    }

    /// <summary>O cadastro já concluído por quem avalia, com o parecer que <see cref="Aceite"/> descreve.</summary>
    internal static async Task<CenarioDoParecerDeTeste> ComParecerAsync()
    {
        CenarioDoParecerDeTeste cenario = new();
        ParecerEmClaro? gravado = null;
        cenario.Cifrador.When(cifrador => cifrador.CifrarAsync(Arg.Any<ParecerEmClaro>(), Arg.Any<CancellationToken>()))
            .Do(chamada => gravado ??= chamada.Arg<ParecerEmClaro>());
        ParecerDaBanca primeiro = (await cenario.GravarAsync((await cenario.PrepararAsync()).Value!)).Value!;
        cenario.Avaliacoes.ObterUltimoParecerAsync(cenario.Avaliacao.Id, Arg.Any<CancellationToken>()).Returns(primeiro);
        cenario.Cifrador.DecifrarAsync(primeiro, Arg.Any<CancellationToken>()).Returns(_ => gravado!);
        cenario.Unidade.ClearReceivedCalls();
        return cenario;
    }

    /// <summary>Outra versão em vigor, resultado publicado, envio aberto, cadastro com outra pessoa e inscrição cancelada, ao mesmo tempo.</summary>
    internal static CenarioDoParecerDeTeste ComTudoRecusado()
    {
        CenarioDoParecerDeTeste cenario = new();
        cenario.EntrarEmVigorOutraVersao();
        cenario.PublicarResultado();
        cenario.EncerrarOEnvioEm(Instante.AddDays(2));
        cenario.EntregarAOutraPessoa();
        cenario.CancelarAInscricao();
        return cenario;
    }

    internal IProcessoSeletivoRepository Processos { get; } = Substitute.For<IProcessoSeletivoRepository>();
    internal IAtoDoProcessoRepository Atos { get; } = Substitute.For<IAtoDoProcessoRepository>();
    internal IDesignacoesDeQuemAvaliaRepository Designacoes { get; } = Substitute.For<IDesignacoesDeQuemAvaliaRepository>();
    internal IAvaliacoesDaConvocacaoRepository Avaliacoes { get; } = Substitute.For<IAvaliacoesDaConvocacaoRepository>();
    internal ICadastroDaBancaRepository Cadastros { get; } = Substitute.For<ICadastroDaBancaRepository>();
    internal IVerificadorDeAcesso Verificador { get; } = Substitute.For<IVerificadorDeAcesso>();
    internal ICifradorDoParecer Cifrador { get; } = Substitute.For<ICifradorDoParecer>();
    internal IAgendaDasBancasRepository Agenda { get; } = Substitute.For<IAgendaDasBancasRepository>();
    private readonly List<Guid> _enviosNovos = [];

    internal IRascunhosDaConferenciaRepository Rascunhos { get; } = Substitute.For<IRascunhosDaConferenciaRepository>();
    internal IUnitOfWork Unidade { get; } = Substitute.For<IUnitOfWork>();
    internal IComprovanteDaInscricaoRepository Comprovantes { get; } = Substitute.For<IComprovanteDaInscricaoRepository>();
    internal IInscricaoRepository Inscricoes { get; } = Substitute.For<IInscricaoRepository>();
    internal IChamadasPublicadasReader Chamadas { get; } = Substitute.For<IChamadasPublicadasReader>();
    internal EncaminhamentoDaConvocacao Encaminhamento { get; }
    internal AtoAutorizadoDaBanca Ato { get; }
    internal DesignacaoNaBanca Designacao { get; }
    internal AvaliacaoDaConvocacao Avaliacao { get; }
    internal Guid ChamadaId { get; } = Guid.CreateVersion7();
    internal Guid ComprovanteId { get; } = Guid.CreateVersion7();

    /// <summary>O comprovante do documento a decidir e o do envio da inscrição, de que só se leram respostas.</summary>
    internal IReadOnlyList<Guid> ComprovantesLidos => [ComprovanteId, _comprovanteDaInscricaoId, .. _enviosNovos];

    /// <summary>Um envio posterior sem documento a decidir: a banca passa a ler mais um comprovante.</summary>
    internal Guid ReenviarSoRespostas()
    {
        Guid comprovante = Guid.CreateVersion7();
        _enviosNovos.Add(comprovante);
        return comprovante;
    }

    internal ItensDaAnalise Itens { get; }

    /// <summary>A escolha da lista de conferência que a leitura do cadastro traz; nula quando a unidade não escolheu.</summary>
    internal Guid? EscolhaDaListaId { get; set; }

    internal string ETag => RevisaoDoCadastro.ETagDe(VersaoDaLinha, ComprovantesLidos, EscolhaDaListaId);

    internal ParecerInformado Aceite(string texto = "Os documentos atendem ao edital.") =>
        new(_motivoId, texto, [new(Itens.ADecidir[0].ItemId, "ACEITO", null, null, null, null, null)], []);

    internal CadastroLidoParaOParecer Lido() => new(Avaliacao, Designacao.Id, Itens, [],
        [new ArquivosDoItem(Itens.ADecidir[0].ItemId, ComprovanteId, [new string('a', 64)])],
        new ConteudoDoCadastro(
            [new MotivoParaDecidirDto(_motivoId, CodigoComRotulo<TipoMotivoDeDecisao>.De(TipoMotivoDeDecisao.HomologacaoDasInscricoes),
                "M1", "Atende ao edital.", CodigoComRotulo<SentidoDoMotivo>.De(SentidoDoMotivo.Favoravel))],
            [], DocumentosLidos())
        {
            EscolhaDaListaId = EscolhaDaListaId,
            DadosDeclarados = [],
            DadosCalculados = [],
        });

    private ItensDoCadastro DocumentosLidos() => new(Avaliacao.Id, [], Itens, new([], DadosAnalisados.Nenhum, EnviadoEm: Instante, [ComprovanteId])
    {
        ComprovantesDasRespostas = ComprovantesLidos,
        Comprovacao = ItensDaAnaliseDeTeste.ComTudoEnviado(),
        PublicoIndefinido = false,
        Identificacao = new(null, null, null, new Dictionary<(string Grupo, string OcorrenciaId), IdentificacaoDoFamiliar>()),
        DadosLidos = new(
            new(new Dictionary<string, JsonElement>(), new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>()),
            [], new Dictionary<(string Grupo, string OcorrenciaId), string>(), DecisoesDaProjecao.Vazia),
    });

    internal void RegistrarAFalta() => Agenda.TemFaltaVigenteAsync(Avaliacao.Id, Arg.Any<CancellationToken>()).Returns(true);

    internal PedidoSobreOCadastro Pedido(string? etag = null, string? versaoDasMarcacoes = null) =>
        new(_processoId, Ato, Avaliacao.Id, PrecondicaoIfMatch.DeTags([etag ?? ETag]), versaoDasMarcacoes);

    internal CadastroRelido Relido(string? versaoDasMarcacoesGravada = null) =>
        new(Encaminhamento, new(Itens, ComprovantesLidos, EscolhaDaListaId, EnviouNestaConvocacao: true), versaoDasMarcacoesGravada);

    internal Task<Result<ParecerPreparado>> PrepararAsync(ParecerInformado? parecer = null, CadastroLidoParaOParecer? lido = null) =>
        new PreparoDoParecer(Cifrador, Avaliacoes).PrepararAsync(parecer ?? Aceite(), lido ?? Lido(), CancellationToken.None);

    internal Task<Result<CadastroLiberado>> ConferirAsync(PedidoSobreOCadastro? pedido = null, CadastroRelido? relido = null) =>
        Conferencia().ConferirAsync(pedido ?? Pedido(), relido ?? Relido(), Pessoa, Instante, CancellationToken.None);

    private ConferenciaDoEstadoParaOParecer Conferencia() => new(new(Verificador, Designacoes), Busca(), Avaliacoes,
        SituacaoDaBanca(), InicioDaAnalise(), new(Inscricoes), Agenda);

    private InicioDaAnaliseDaConvocacao InicioDaAnalise() => new(Chamadas, Processos, _codecs, DivulgacaoDeTeste.Fuso());

    internal BuscaDoCadastroSobTrava Busca() => new(Avaliacoes, new ConfiguracaoVigenteDoProcesso(Processos, _codecs));

    internal LeituraDaSituacaoDaBanca SituacaoDaBanca() => new(new ConfiguracaoVigenteDoProcesso(Processos, _codecs),
        new(new LeituraDosCiclosDosItens(Atos, new DeclaracoesDeCicloNovoDasVersoes(Processos, _codecs))));

    internal Task<Result<ParecerDaBanca>> GravarAsync(ParecerPreparado preparado) => new GravacaoDoParecer(Avaliacoes, Rascunhos, Unidade)
        .GravarAsync(new(Avaliacao, Designacao), preparado, ComprovantesLidos, Instante, CancellationToken.None);

    /// <summary>O registro inteiro, do cadastro já lido até a gravação.</summary>
    internal Task<Result<ParecerRegistradoDto>> ConcluirAsync(
        ParecerInformado? parecer = null, bool comDocumentos = true, string? versaoDasMarcacoes = null)
    {
        PedidoSobreOCadastro pedido = Pedido(versaoDasMarcacoes: versaoDasMarcacoes);
        ConclusaoDoParecer conclusao = new(Conferencia(), new(Cifrador, Avaliacoes), new(Avaliacoes, Rascunhos, Unidade), Avaliacoes, new(Comprovantes),
            new(Processos, Substitute.For<IComposicaoDaBancaRepository>(), Designacoes, Avaliacoes), Autoria());
        return conclusao.ConcluirAsync(
            new(_processoId, Ato, Avaliacao.Id, pedido.Precondicao, versaoDasMarcacoes, parecer ?? Aceite()),
            new(Avaliacao, Encaminhamento, comDocumentos ? Documentos() : null,
                comDocumentos ? new(Encaminhamento.InscricaoId, 0) : null), CancellationToken.None);
    }

    internal void ReceberEnvio() => Comprovantes.ObterEmissoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
        .Returns([new EmissaoDoComprovante(Encaminhamento.InscricaoId, Instante)]);

    /// <summary>
    /// Os documentos lidos antes das travas. Quem lê e a versão da chamada ficam de fora: só a lista do edital os usa, e o cenário não a lê.
    /// </summary>
    internal DocumentosDoParecer Documentos(IReadOnlyList<ItemAConferirDto>? itensDeConferencia = null)
    {
        CadastroLidoParaOParecer lido = Lido();
        return new(lido.Itens, lido.ItensSemAcesso, lido.Arquivos, ComprovantesLidos,
            new(null!, Avaliacao, null!, lido.Conteudo with { ItensDeConferencia = itensDeConferencia ?? [] }));
    }

    private static AutoriaDoAto Autoria()
    {
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.Issuer.Returns(Pessoa.Emissor);
        usuario.UserId.Returns(Pessoa.ContaId);
        TimeProvider relogio = Substitute.For<TimeProvider>();
        relogio.GetUtcNow().Returns(Instante);
        return new(usuario, relogio);
    }

    internal ConferenciaDoEstadoDoCadastro ConferenciaDeMarcacao() => new(
        new(Verificador, Designacoes), Busca(), Avaliacoes, SituacaoDaBanca());

    internal void DecidirAcesso(ResultadoDoAcesso resultado) =>
        Verificador.AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>())
            .Returns(chamada => DecisaoDeAcessoDeTeste.Tomada(resultado, chamada.Arg<PermissionRequirement>(), chamada.Arg<ResourceContext?>()));

    /// <summary>O fim do período de envio da convocação do cadastro; sem chamar, ele terminou na véspera.</summary>
    internal void EncerrarOEnvioEm(DateTimeOffset fim) => Chamadas.DoProcessoAsync(_processoId, Arg.Any<CancellationToken>())
        .Returns([new ChamadaPublicadaView(
            Encaminhamento.ChamadaId, 1, _faseChave, _versaoDaChamada.Id, fim.AddDays(-5), fim.AddDays(-5), fim, Excluida: false)]);

    internal void EntrarEmVigorOutraVersao()
    {
        VersaoConfiguracao outra = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(_processoId);
        Result<EnvelopeReidratado> mesmoConteudo = _codecs.Reidratar(_versaoVigente);
        _codecs.Reidratar(outra).Returns(mesmoConteudo);
        Processos.ObterVersaoVigenteAsync(_processoId, Instante, Arg.Any<CancellationToken>()).Returns(outra);
    }

    /// <summary>Na versão que a chamada segue, a mesma banca passa a decidir por votação; a vigente continua de ato individual.</summary>
    internal void VotarNaVersaoDaChamada()
    {
        BancaDaEtapa votacao = BancaQueAvaliaCadastrosDeTeste.Criar(modo: ModoDeDeliberacao.ColegiadaComVotacao);
        BancaDaEtapa mesmaBanca = BancaDaEtapa.ReconstruirDosDadosSalvos(_banca.Chave, _banca.Id, votacao.Tipo, votacao.RegraDeDeliberacao);
        DivulgacaoDeTeste.ConfigurarVersao(Processos, _codecs, _versaoDaChamada, Configuracao(
            [FaseSemHomologacao(Fase, BancaDeHomologacao("banca_da_fase"))],
            Etapa("entrevista", "ENTREVISTA", notaDeOrigemNoEnem: false, Fase, [mesmaBanca])));
    }

    /// <summary>A configuração em vigor, que uma retificação deixou diferente da que a chamada segue.</summary>
    internal void RetificarAVigente(ConfiguracaoPublicada configuracao) =>
        DivulgacaoDeTeste.ConfigurarVersao(Processos, _codecs, _versaoVigente, configuracao);

    internal void CancelarAInscricao() => InscricaoNaSituacao(SituacaoInscricao.Cancelada);

    private void InscricaoNaSituacao(SituacaoInscricao situacao) =>
        Inscricoes.ObterVinculoAsync(Encaminhamento.InscricaoId, Arg.Any<CancellationToken>()).Returns(
            new VinculoDaInscricao(Encaminhamento.InscricaoId, _processoId, situacao, _versaoDaChamada.Id, OfertaCursoId: null, OfertaCursoSegundaOpcaoId: null));

    internal void EncerrarABanca() => Cadastros.ListarEncerradasAsync(
            _processoId, Arg.Is<IReadOnlyCollection<Guid>>(pedidas => pedidas.SequenceEqual(new[] { _banca.Id })), Arg.Any<CancellationToken>())
        .Returns(new HashSet<Guid> { _banca.Id });

    internal void RetirarOCadastroDaBanca() =>
        Avaliacoes.ObterNaBancaAsync(Avaliacao.Id, _banca.Id, Arg.Any<CancellationToken>()).Returns((CadastroNaBanca?)null);

    internal void EntregarAOutraPessoa() => Avaliacao.Atribuir(
        DesignacaoNaBanca.Criar(_banca.Id, new PessoaDaBanca("emissor-de-teste", "outra"), TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Instante),
        new PessoaDaBanca("emissor-de-teste", "presidencia"), TextoSensivelCifrado.Reidratar([1]), Instante);

    /// <summary>A permissão vale na etapa, mas não para a inscrição deste cadastro.</summary>
    internal void NegarAcessoAInscricao() =>
        Verificador.ExigirAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext>(), Arg.Any<CancellationToken>())
            .Returns(ResultadoDoAcesso.Negado);

    /// <summary>A leitura anterior às travas, do cadastro informado.</summary>
    internal Task<Result<CadastroLidoAntesDasTravas>> LerAsync(Guid avaliacaoId)
    {
        Reader.ObterAsync(Arg.Any<CadastrosVisiveis>(), Avaliacao.Id, Arg.Any<CancellationToken>())
            .Returns(new CadastroRecebido(Avaliacao, Encaminhamento) { VersaoDaAvaliacao = VersaoDaLinha });
        LeituraDoCadastroAntesDasTravas leitura = new(new QuemLeOsCadastros(Verificador, Designacoes, Autoria()), Reader,
            new AcessoAoCadastro(new(Verificador, Designacoes, Autoria()), Reader, Verificador,
                new ConfiguracaoVigenteDoProcesso(Processos, _codecs), InicioDaAnalise(), TimeProvider.System), null!, null!);
        return leitura.LerAsync(Ato, _processoId, avaliacaoId, BancaQueAnalisaCadastros.QueDistribui, CancellationToken.None);
    }

    private ICadastrosDaBancaReader Reader { get; } = Substitute.For<ICadastrosDaBancaReader>();

    internal void PublicarResultado() => Atos.ListarDoProcessoAsync(_processoId, Arg.Any<CancellationToken>()).Returns([AtoDeResultado()]);

    private AtoDoProcesso AtoDeResultado() => AtoDoProcesso.Registrar(
        new NovoAtoDoProcesso(
            Guid.CreateVersion7(), _processoId, CenarioDosProdutosPrevistos.Materia, "Resultado", "5/2027", new DateOnly(2027, 1, 20),
            "Diretor do CEPS", "ceps", "certame-de-teste", Guid.CreateVersion7(), [],
            PublicacaoDoItem: PublicacaoDoItemDoEdital.Original(IdentidadeDoItemDoEdital.DaEtapa(_etapa, _produto),
                PublicacaoDoItemDoEdital.PrimeiroCiclo, contexto: new ContextoDaPublicacao(ChamadaId, Guid.CreateVersion7(), _banca.Id)),
            AtoCorrigidoId: null, MotivoDaCorrecao: null),
        Instante).Value!;

    private EncaminhamentoDaConvocacao EncaminharABanca() =>
        EncaminhamentoDaConvocacao.Criar(new(ChamadaId, NumeroDaChamada.Criar(1).Value!, _processoId, _versaoDaChamada.Id),
            new(Guid.CreateVersion7(), Guid.CreateVersion7(), "AC"), _banca.Id, _banca.Id, Instante);

    private void PrepararLeituras(FaseCronograma fase)
    {
        ConfiguracaoPublicada configuracao = Configuracao([fase], _etapa);
        DecidirAcesso(ResultadoDoAcesso.Permitido);
        DivulgacaoDeTeste.ConfigurarVersao(Processos, _codecs, _versaoDaChamada, configuracao);
        DivulgacaoDeTeste.ConfigurarDivulgada(Processos, _codecs, _versaoVigente, configuracao);
        PrepararAsVersoesDoProcesso();
        PrepararOEnvioNaFase(fase);
        Atos.ListarDoProcessoAsync(_processoId, Arg.Any<CancellationToken>()).Returns([]);
        Designacoes.ObterEmExercicioAsync(_banca.Id, Pessoa, Instante, Arg.Any<CancellationToken>()).Returns(Designacao);
        Avaliacoes.ObterNaBancaAsync(Avaliacao.Id, _banca.Id, Arg.Any<CancellationToken>()).Returns(new CadastroNaBanca(
            Avaliacao, _versaoDaChamada.Id, Encaminhamento.ChamadaId, Encaminhamento.ConvocacaoId, Encaminhamento.InscricaoId));
        Avaliacoes.ObterVersaoDaLinha(Avaliacao).Returns(VersaoDaLinha);
        Cifrador.CifrarAsync(Arg.Any<ParecerEmClaro>(), Arg.Any<CancellationToken>()).Returns(chamada => Cifrado(chamada.Arg<ParecerEmClaro>()));
    }

    private void PrepararOEnvioNaFase(FaseCronograma fase)
    {
        _faseChave = fase.Chave.Valor;
        EncerrarOEnvioEm(Instante.AddDays(-1));
        InscricaoNaSituacao(SituacaoInscricao.Enviada);
    }

    private void PrepararAsVersoesDoProcesso()
    {
        Processos.ObterVersoesAsync(_processoId, Arg.Any<CancellationToken>()).Returns([_versaoDaChamada, _versaoVigente]);
        Processos.ObterVersaoVigenteAsync(_processoId, Instante, Arg.Any<CancellationToken>()).Returns(_versaoVigente);
        Processos.ObterVersaoDoProcessoAsync(_processoId, _versaoDaChamada.Id, Arg.Any<CancellationToken>()).Returns(_versaoDaChamada);
    }

    /// <summary>A cifra de teste: os identificadores são os do parecer, e o conteúdo é um byte qualquer.</summary>
    private static ParecerCifrado Cifrado(ParecerEmClaro parecer) => new(
        parecer.Conteudo.ParecerId,
        ConteudoCifradoDoParecer.Reidratar([1]),
        [.. parecer.Documentos.Select(static documento => new ItemCifradoDoParecer(
            documento.Conteudo.ItemDoParecerId, documento.ItemId, documento.ComprovanteId, ConteudoCifradoDoParecer.Reidratar([2])))],
        ConteudoCifradoDasMarcacoes.Reidratar([3]));
}
