namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.ListaDeConferenciaDaAnalise;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Uma banca de análise de documentos com a pessoa designada que consulta os cadastros dela. As permissões, as versões publicadas e os
/// cadastros são os que o teste declarar. O período de envio das convocações terminou na véspera, salvo o que o teste reabrir.
/// </summary>
internal sealed partial class CenarioDaConsultaDosCadastros
{
    internal const string NumeroDaInscricao = "2027000001";
    internal const string NomeDaPessoa = "Pessoa de Teste";
    internal const string ChaveDaBanca = "banca_da_etapa";
    internal const int NumeroDaChamadaRecebida = 3;
    internal const uint VersaoDaLinha = 7;
    internal static readonly PessoaDaBanca Pessoa = new("emissor-de-teste", "avaliadora", "Avaliadora de teste");
    internal static readonly DateTimeOffset Instante = new(2027, 2, 2, 12, 0, 0, TimeSpan.Zero);

    private readonly IUserContext _usuario = Substitute.For<IUserContext>();
    private readonly TimeProvider _relogio = Substitute.For<TimeProvider>();
    private readonly DecisoesDeAcessoDeTeste _acesso;
    private readonly List<FormularioEnviado> _formularios = [];
    private readonly List<ComprovanteDoEnvio> _comprovantes = [];
    private readonly Dictionary<Guid, string> _rendaPorEnvio = [];
    private readonly List<ConvocacaoView> _convocadas = [];
    private readonly List<ChamadaPublicadaView> _chamadasDoResumo = [];
    private readonly HashSet<Guid> _versoesDasChamadas = [];
    private readonly IConvocacaoReader _convocacoes = Substitute.For<IConvocacaoReader>();
    private readonly IChamadasPublicadasReader _chamadas = Substitute.For<IChamadasPublicadasReader>();
    private readonly IAtoDoProcessoRepository _atos = Substitute.For<IAtoDoProcessoRepository>();

    internal CenarioDaConsultaDosCadastros(params PermissaoSelecao[] permissoes)
        : this(publico: null, permissoes)
    {
    }

    internal CenarioDaConsultaDosCadastros(PredicadoDnf? publico, params PermissaoSelecao[] permissoes)
        : this(BancaQueAvaliaCadastrosDeTeste.Criar(limite: 5, tipo: TipoDeBanca.AnaliseDocumental), publico, permissoes)
    {
    }

    internal CenarioDaConsultaDosCadastros(BancaDaEtapa banca, params PermissaoSelecao[] permissoes)
        : this(banca, publico: null, permissoes)
    {
    }

    private CenarioDaConsultaDosCadastros(BancaDaEtapa banca, PredicadoDnf? publico, PermissaoSelecao[] permissoes)
    {
        Banca = banca;
        Etapa = BancasDaChamadaDeTeste.Etapa(1, publico, banca);
        Documentos = new(Processo.InscricaoId);
        _acesso = new DecisoesDeAcessoDeTeste("avaliadora", permissoes).DesignadaA(banca.Id);
        Ato = new(Guid.CreateVersion7(), new UnidadeDaFase(Guid.CreateVersion7(), UnidadesDeTeste.Ceps.OrigemId), Guid.CreateVersion7(),
            VinculosDaBanca.From(Guid.CreateVersion7(), banca.Id, Etapa.Id, Guid.CreateVersion7()).Value!);
        Designacao = Designar(Pessoa);
        Autenticar();
        _relogio.GetUtcNow().Returns(Instante);
        Designacoes.ObterEmExercicioAsync(banca.Id, Pessoa, Instante, Arg.Any<CancellationToken>())
            .ReturnsForAnyArgs(chamada => EhQuemConsulta(chamada.Arg<PessoaDaBanca>().ContaId) ? Designacao : null);
        PrepararAsLeituras();
    }

    // A pessoa do cenário, ou outra da banca quando o teste passa a atuar como ela.
    private bool EhQuemConsulta(string contaId) => contaId == Pessoa.ContaId || contaId == Designacao?.Pessoa.ContaId;

    private void Autenticar()
    {
        _usuario.Issuer.Returns(Pessoa.Emissor);
        _usuario.UserId.Returns(Pessoa.ContaId);
    }

    private void PrepararAsLeituras()
    {
        SemCadastros();
        PrepararOsDocumentos();
        PrepararASituacao();
        Atos = new(this);
    }

    private void SemCadastros()
    {
        Reader.ListarAsync(default!, default).ReturnsForAnyArgs(new PaginaDeCadastros([], null, null, null));
        Reader.ListarOrigensAsync(default!, default).ReturnsForAnyArgs([]);
        Reader.ListarTodosAsync(default!, default!, default).ReturnsForAnyArgs([]);
        Reader.ListarPorNumeroAsync(default!, default!, default!, default, default).ReturnsForAnyArgs([]);
        // Como o repositório, devolve uma entrada por designação pedida, com o nome ausente quando não há.
        Designacoes.ObterNomesAsync(default!, default, default).ReturnsForAnyArgs(chamada =>
            (chamada.Arg<IReadOnlyCollection<Guid>?>() ?? []).ToDictionary(static id => id, static _ => (string?)null));
        Numeros.LerAsync(default, default!, default).ReturnsForAnyArgs(chamada =>
            chamada.Arg<IReadOnlyCollection<Guid>>().ToDictionary(static id => id, static _ => NumeroDaInscricao));
        Identificacao.LerNomesAsync(default, default!, default).ReturnsForAnyArgs(
            new Dictionary<Guid, string> { [Processo.InscricaoId] = NomeDaPessoa });
        Reader.ListarVersoesDasChamadasAsync(Banca.Id, Arg.Any<CancellationToken>()).Returns(_ => [.. _versoesDasChamadas]);
        Reader.ContarEmAnaliseAsync(default!, default).ReturnsForAnyArgs(new Dictionary<Guid, int>());
    }

    internal CenarioDosDadosAnalisados Processo { get; } = new() { ComHabilitacao = true };
    internal DocumentosEntreguesDeTeste Documentos { get; }

    /// <summary>O envio da inscrição: só quem se inscreveu é convocado.</summary>
    internal Guid EnvioDaInscricao { get; private set; }

    internal IArquivoDoCandidatoStorage Armazenamento { get; } = Substitute.For<IArquivoDoCandidatoStorage>();
    internal ILeitorDosEnviosDasInscricoes Envios { get; } = Substitute.For<ILeitorDosEnviosDasInscricoes>();
    internal ICadastrosDaBancaReader Reader { get; } = Substitute.For<ICadastrosDaBancaReader>();
    internal INumerosDasInscricoes Numeros { get; } = Substitute.For<INumerosDasInscricoes>();
    internal IIdentificacaoDasInscricoes Identificacao { get; } = Substitute.For<IIdentificacaoDasInscricoes>();
    internal IDesignacoesDeQuemAvaliaRepository Designacoes { get; } = Substitute.For<IDesignacoesDeQuemAvaliaRepository>();
    internal IMotivoDeDecisaoDoProcessoRepository Motivos { get; } = Substitute.For<IMotivoDeDecisaoDoProcessoRepository>();
    internal IAvaliacoesDaConvocacaoRepository Avaliacoes { get; } = Substitute.For<IAvaliacoesDaConvocacaoRepository>();
    internal IAgendaDasBancasRepository Agenda { get; } = Substitute.For<IAgendaDasBancasRepository>();
    internal ICadastroDaBancaRepository Cadastramento { get; } = Substitute.For<ICadastroDaBancaRepository>();
    internal ICifradorDoParecer Cifrador { get; } = Substitute.For<ICifradorDoParecer>();
    internal IRascunhosDaConferenciaRepository Rascunhos { get; } = Substitute.For<IRascunhosDaConferenciaRepository>();
    internal BancaDaEtapa Banca { get; }
    internal EtapaProcesso Etapa { get; }
    internal AtoAutorizadoDaBanca Ato { get; private set; }
    internal IVotacoesDaAvaliacaoRepository Votacoes { get; } = Substitute.For<IVotacoesDaAvaliacaoRepository>();
    internal IComprovanteDaInscricaoRepository Comprovantes { get; } = Substitute.For<IComprovanteDaInscricaoRepository>();
    internal AtosDaVotacaoDeTeste Atos { get; private set; } = null!;
    internal DesignacaoNaBanca? Designacao { get; set; }
    internal IVerificadorDeAcesso Verificador => _acesso.Verificador;

    internal void EncerrarABanca() => Cadastramento.ListarEncerradasAsync(
            Processo.ProcessoId, Arg.Is<IReadOnlyCollection<Guid>>(pedidas => pedidas.SequenceEqual(new[] { Banca.Id })), Arg.Any<CancellationToken>())
        .Returns(new HashSet<Guid> { Banca.Id });

    internal void AtuarComo(DesignacaoNaBanca designacao)
    {
        Designacao = designacao;
        _usuario.UserId.Returns(designacao.Pessoa.ContaId);
    }

    /// <summary>A configuração muda depois de o acesso ter sido decidido.</summary>
    internal void MudarAConfiguracaoDepoisDoAcesso() =>
        Ato = new(Guid.CreateVersion7(), Ato.Fase, Ato.TipoFaseOrigemId, Ato.Vinculos);

    internal AutoriaDoAto Autoria() => new(_usuario, _relogio);

    internal DesignacaoNaBanca Designar(PessoaDaBanca pessoa) =>
        DesignacaoNaBanca.Criar(Banca.Id, pessoa, TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Instante);

    /// <summary>Publica a próxima versão, com a banca e os itens que ela confere.</summary>
    internal Guid Publicar(params ItemDeConferencia[] itens)
    {
        Processo.ItensDeConferencia[ChaveDaBanca] = itens;
        Guid versao = Processo.Publicar([Etapa, .. OutrasEtapas], [.. Exigencias]);
        // O ato é autorizado na versão que está em vigor no pedido.
        Ato = new(versao, Ato.Fase, Ato.TipoFaseOrigemId, Ato.Vinculos);
        return versao;
    }

    /// <summary>As demais etapas da próxima versão publicada, como a de pré-análise e a biopsicossocial.</summary>
    internal List<EtapaProcesso> OutrasEtapas { get; } = [];

    /// <summary>As exigências de documento da próxima versão publicada.</summary>
    internal List<RegraDeComprovacao> Exigencias { get; } = [];

    /// <summary>O envio do formulário da habilitação na convocação informada, com a renda que a pessoa declarou e o vínculo que o comprovante guardou.</summary>
    internal DateTimeOffset EnviarHabilitacao(Guid convocacaoId, string renda, VinculoVerificado? vinculo = null)
    {
        _rendaPorEnvio[Enviar(convocacaoId, "HABILITACAO", vinculo)] = renda;
        return _comprovantes[^1].Instante;
    }

    /// <summary>Um documento verificado, entregue no envio da inscrição, que o cadastro de uma convocação aproveita.</summary>
    internal void EntregarNaInscricao(DocumentoExigido exigencia)
    {
        Guid envio = _formularios.Single(static formulario => formulario.ConvocacaoId is null).PreenchimentoId;
        _ = Documentos.Entregar(envio, exigencia, membro: null);
    }

    // O reenvio é do mesmo formulário, com um comprovante novo.
    private Guid Enviar(Guid? convocacaoId, string formulario, VinculoVerificado? vinculo = null)
    {
        FormularioEnviado? enviado = _formularios.Find(f => f.ConvocacaoId == convocacaoId && f.FormularioCodigo == formulario);
        if (enviado is null) _formularios.Add(enviado = new(Guid.CreateVersion7(), Processo.InscricaoId, convocacaoId, formulario, Instante.AddSeconds(_comprovantes.Count)));
        _comprovantes.Add(new(Guid.CreateVersion7(), Processo.InscricaoId, convocacaoId, convocacaoId is null ? null : formulario,
            Instante.AddSeconds(_comprovantes.Count), vinculo));
        return enviado.PreenchimentoId;
    }

    internal static ItemDeConferencia Item(string chave, int posicao, PredicadoDnf? condicao = null) =>
        ItemDeConferencia.Criar(BancasDaChamadaDeTeste.Chave(chave), $"Conferir {chave}", posicao, condicao);

    /// <summary>Um cadastro da inscrição do cenário, com a pessoa informada ou disponível.</summary>
    internal CadastroRecebido Receber(Guid versaoId, DesignacaoNaBanca? com = null, string modalidade = "LB_PPI", Guid? inscricaoId = null)
    {
        EncaminhamentoDaConvocacao encaminhamento = EncaminhamentoDaConvocacao.Criar(
            new(Guid.CreateVersion7(), NumeroDaChamada.Criar(NumeroDaChamadaRecebida).Value!, Processo.ProcessoId, versaoId),
            new(Guid.CreateVersion7(), inscricaoId ?? Processo.InscricaoId, modalidade), Banca.Id, Banca.Id, Instante);
        AvaliacaoDaConvocacao avaliacao = AvaliacaoDaConvocacao.Do(encaminhamento);
        if (com is not null) avaliacao.Assumir(com, Instante);
        CadastroRecebido cadastro = new(avaliacao, encaminhamento) { VersaoDaAvaliacao = VersaoDaLinha };
        _convocadas.Add(Convocada(encaminhamento, Instante.AddDays(-1)));
        _versoesDasChamadas.Add(versaoId);
        Reader.ObterAsync(Arg.Is<CadastrosVisiveis>(visiveis => visiveis.BancaId == Banca.Id), avaliacao.Id, Arg.Any<CancellationToken>()).Returns(cadastro);
        return cadastro;
    }

    /// <summary>O período de envio da convocação do cadastro passa a terminar daqui a três dias.</summary>
    internal void ReabrirOEnvio(CadastroRecebido cadastro)
    {
        _convocadas.RemoveAll(convocada => convocada.Id == cadastro.Encaminhamento.ConvocacaoId);
        _convocadas.Add(Convocada(cadastro.Encaminhamento, Instante.AddDays(3)));
    }

    /// <summary>As origens dos cadastros que o resumo mostra, com o último dia de envio de cada chamada; sem informar, a véspera.</summary>
    internal void ReceberDasChamadas(DateTimeOffset? fimDoEnvio, params OrigemDosCadastros[] origens)
    {
        DateTimeOffset fim = fimDoEnvio ?? Instante.AddDays(-1);
        Reader.ListarOrigensAsync(default!, default).ReturnsForAnyArgs(origens);
        _chamadasDoResumo.AddRange(origens.DistinctBy(static origem => origem.ChamadaId).Select(origem => new ChamadaPublicadaView(origem.ChamadaId,
            origem.NumeroDaChamada.Valor, BancasDaChamadaDeTeste.ChaveDaFase.Valor, origem.VersaoConfiguracaoId, fim.AddDays(-10), fim.AddDays(-10), fim, Excluida: false)));
    }

    /// <summary>Sai o resultado definitivo da etapa da banca para a chamada do cadastro.</summary>
    internal void PublicarResultado(CadastroRecebido cadastro)
    {
        ProdutoDaEtapa produto = ProdutoDaEtapa.Criar(CenarioDosProdutosPrevistos.Materia, PapelDaPublicacaoPrevista.Definitivo);
        Etapa.DefinirProdutos([produto]);
        AtoDoProcesso resultado = AtoDoProcesso.Registrar(new NovoAtoDoProcesso(
            Guid.CreateVersion7(), Processo.ProcessoId, CenarioDosProdutosPrevistos.Materia, "Resultado", "5/2027", new DateOnly(2027, 1, 20),
            "Diretor do CEPS", "ceps", "certame-de-teste", Guid.CreateVersion7(), [],
            PublicacaoDoItem: PublicacaoDoItemDoEdital.Original(IdentidadeDoItemDoEdital.DaEtapa(Etapa, produto),
                PublicacaoDoItemDoEdital.PrimeiroCiclo,
                contexto: new ContextoDaPublicacao(cadastro.Encaminhamento.ChamadaId, Guid.CreateVersion7(), Banca.Id)),
            AtoCorrigidoId: null, MotivoDaCorrecao: null), Instante).Value!;
        _atos.ListarDoProcessoAsync(Processo.ProcessoId, Arg.Any<CancellationToken>()).Returns([resultado]);
    }

    /// <summary>De que a leitura do cadastro sai: o envio da inscrição e os desta convocação.</summary>
    internal IReadOnlyCollection<Guid> ComprovantesDaLeitura(CadastroRecebido cadastro) =>
        [.. _comprovantes.Where(comprovante => comprovante.ConvocacaoId is null || comprovante.ConvocacaoId == cadastro.Encaminhamento.ConvocacaoId)
            .GroupBy(static comprovante => (comprovante.ConvocacaoId, comprovante.FormularioCodigo))
            .Select(static doMesmoEnvio => doMesmoEnvio.Max(static comprovante => comprovante.Id))];

    private ConvocacaoView Convocada(EncaminhamentoDaConvocacao encaminhamento, DateTimeOffset fimDoEnvio) => new(
        encaminhamento.ConvocacaoId, encaminhamento.ChamadaId, encaminhamento.InscricaoId, 1, Processo.ProcessoId, BancasDaChamadaDeTeste.ChaveDaFase.Valor, encaminhamento.VersaoConfiguracaoId,
        new PeriodoDeEnvioView(fimDoEnvio.AddDays(-10), fimDoEnvio),
        new GrupoDeVagasDeOrigemView(Guid.CreateVersion7(), encaminhamento.ModalidadeDeOrigemCodigo, "Modalidade de teste"));

    private void PrepararASituacao()
    {
        _convocacoes.OfertasDeCursoAsync(default!, default).ReturnsForAnyArgs(
            chamada => chamada.Arg<IReadOnlyCollection<Guid>>().ToDictionary(static id => id, static _ => Guid.CreateVersion7()));
        _convocacoes.DaInscricaoAsync(default, default).ReturnsForAnyArgs(_ => [.. _convocadas]);
        _chamadas.DoProcessoAsync(default, default).ReturnsForAnyArgs(_ => [.. _chamadasDoResumo, .. _convocadas.Select(static convocada => new ChamadaPublicadaView(
            convocada.ChamadaId, convocada.NumeroDaChamada, convocada.FaseChave, convocada.VersaoConfiguracaoId, convocada.PeriodoDeEnvio.Inicio,
            convocada.PeriodoDeEnvio.Inicio, convocada.PeriodoDeEnvio.Fim, Excluida: false))]);
        _atos.ListarDoProcessoAsync(Processo.ProcessoId, Arg.Any<CancellationToken>()).Returns([]);
        Processo.Processos.ObterVersaoVigenteAsync(Processo.ProcessoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(_ => Processo.Vigente);
        Processo.Inscricoes.ObterVinculoAsync(Processo.InscricaoId, Arg.Any<CancellationToken>()).Returns(_ => new VinculoDaInscricao(
            Processo.InscricaoId, Processo.ProcessoId, SituacaoDaInscricao, Guid.CreateVersion7(), OfertaCursoId: null, OfertaCursoSegundaOpcaoId: null));
    }

    /// <summary>A situação em que a conferência da banca encontra a inscrição.</summary>
    internal SituacaoInscricao SituacaoDaInscricao { get; set; } = SituacaoInscricao.Enviada;

    internal void Listar(params CadastroRecebido[] cadastros) =>
        Reader.ListarAsync(default!, default).ReturnsForAnyArgs(new PaginaDeCadastros(cadastros, null, null, cadastros.Length));

    internal MotivoDeDecisaoDoProcesso Motivo(TipoMotivoDeDecisao tipo, string codigo, LugarDaDecisao? lugar = null, string? subclassificacao = null)
    {
        MotivoDeDecisao origem = MotivoDeDecisao.Criar(new(tipo.Codigo(), codigo, $"Descrição de {codigo}", subclassificacao, SentidoDoMotivo.Desfavoravel)).Value!;
        return MotivoDeDecisaoDoProcesso.Copiar(Processo.ProcessoId, lugar ?? LugarDaDecisao.DaEtapa(Etapa.Id), origem, 1, "Justificativa interna");
    }

    internal Task<Result<ListaDeCadastrosDaBanca>> ListarAsync(FiltroDeCadastros? filtro = null, bool atribuidaAMim = false) =>
        ListarCadastrosDaBancaQueryHandler.Handle(
            new(Processo.ProcessoId, Ato, filtro ?? new(null, null, null), new(null, null, 20, PaginationDirection.Next, IncluirTotal: true))
            {
                AtribuidaAMim = atribuidaAMim,
            },
            Cadastros(), Listagem(), CancellationToken.None);

    private ListagemDosCadastros Listagem() => new(Reader, Processo.Configuracoes, Projecao(),
        new VotacaoNaListaDeCadastros(Votacoes, Autoria()), new(Verificador));

    /// <summary>Os cadastros que a banca tem dentro dos filtros, entre os quais a busca por nome procura.</summary>
    internal void Filtrar(params CadastroRecebido[] cadastros) => Reader.ListarTodosAsync(default!, default!, default).ReturnsForAnyArgs(cadastros);

    internal void AcharPeloNumero(params CadastroRecebido[] cadastros) =>
        Reader.ListarPorNumeroAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(cadastros);

    internal Task<Result<ResultadoDaBuscaNosCadastrosDto>> BuscarAsync(PedidoDeBuscaNosCadastros pedido) =>
        BuscarCadastrosDaBancaQueryHandler.Handle(new(Processo.ProcessoId, Ato, pedido), Cadastros(),
            new BuscaNosCadastros(Reader, Processo.Configuracoes, Projecao(),
                new VotacaoNaListaDeCadastros(Votacoes, Autoria()), new(Verificador), Verificador),
            CancellationToken.None);

    internal Task<Result<ResumoDosCadastrosDto>> ResumirAsync() => ObterResumoDosCadastrosQueryHandler.Handle(
        new(Processo.ProcessoId, Ato), Cadastros(), new ResumoDosCadastros(Reader, Processo.Configuracoes, Inicio(), _relogio), CancellationToken.None);

    internal Task<IReadOnlyList<DesignacaoEmExercicioDto>> ListarDesignacoesAsync() =>
        ListarDesignacoesEmExercicioQueryHandler.Handle(new(Ato), Designacoes, Reader, _relogio, CancellationToken.None);

    internal Task<Result<CadastroAbertoDto>> AbrirAsync(Guid avaliacaoId)
    {
        AcessoAoConteudoDoCadastro acesso = Conteudo();
        (LeituraDosCadastros leitura, ApuracaoDosCadastros apuracao) = LeituraDosEnvios();
        ItensDeConferenciaDoCadastro itens = new(leitura, apuracao, acesso, Escolhas);
        ConteudoLidoPelaBanca conteudos = new(Motivos, itens, new ItensDoCadastroAberto(new(acesso, leitura, apuracao)));
        return ObterCadastroDaBancaQueryHandler.Handle(new(Processo.ProcessoId, Ato, avaliacaoId),
            new AberturaDoCadastro(Cadastros(), Projecao(), conteudos,
                new(Avaliacoes, Cifrador, Designacoes, itens), new(Rascunhos, Cifrador, itens), PreAnalise(), new(DoParecer(), DaDevolucao())),
            CancellationToken.None);
    }

    internal Task<Result<AcessoArquivoDoCandidatoDto>> AbrirArquivoAsync(Guid avaliacaoId, Guid arquivoId, ILogger? logger = null,
        FormaDeEntregaDoArquivo forma = FormaDeEntregaDoArquivo.ParaBaixar)
    {
        AcessoAoConteudoDoCadastro acesso = Conteudo();
        (LeituraDosCadastros leitura, ApuracaoDosCadastros apuracao) = LeituraDosEnvios();
        EmissaoDoAcessoAoArquivo emissao = new(new DocumentosEnviadosDaInscricao(Documentos.Repositorio, Substitute.For<ICorrecaoPendenteRepository>(),
            new CenarioDosDocumentosDaInscricaoDeTeste().ResolverPermissao()), Armazenamento, _relogio);
        return ObterAcessoAoArquivoDaAvaliacaoQueryHandler.Handle(new(Processo.ProcessoId, Ato, avaliacaoId, arquivoId, forma),
            new AberturaDoArquivoDoCadastro(Cadastros(), Documentos.Repositorio, acesso, new(new(acesso, leitura, apuracao)), emissao),
            _usuario, logger ?? NullLogger.Instance, CancellationToken.None);
    }

    internal Task<Result<CampoReveladoDto>> RevelarCpfAsync(Guid avaliacaoId, ILogger? logger = null) =>
        RevelarCpfDoCadastroQueryHandler.Handle(new(Processo.ProcessoId, Ato, avaliacaoId),
            new RevelacaoDoCpfDoCadastro(Cadastros(), LeituraDosEnvios().Leitura, Processo.Respostas), _usuario, logger ?? NullLogger.Instance, CancellationToken.None);

    /// <summary>A leitura que a devolução faz antes dos bloqueios, sobre os mesmos envios e permissões da consulta.</summary>
    internal Task<Result<CadastroLidoParaADevolucao>> LerParaADevolucaoAsync(Guid avaliacaoId) => LeituraDaDevolucao().LerAsync(
        new(Processo.ProcessoId, Ato, avaliacaoId, PrecondicaoIfMatch.DeTags(["\"qualquer\""]), "Motivo de teste."), CancellationToken.None);

    internal LeituraDoCadastroParaADevolucao LeituraDaDevolucao()
    {
        (LeituraDosCadastros leitura, ApuracaoDosCadastros apuracao) = LeituraDosEnvios();
        return new(new(QuemLe(), Reader, Cadastros()), new(new(Conteudo(), leitura, apuracao)), ItensDeConferencia(), new(Comprovantes));
    }

    /// <summary>As listas de conferência que a unidade escolheu para as análises.</summary>
    internal EscolhasDeListaEmMemoria Escolhas { get; } = new([]);

    internal ItensDeConferenciaDoCadastro ItensDeConferencia()
    {
        (LeituraDosCadastros leitura, ApuracaoDosCadastros apuracao) = LeituraDosEnvios();
        return new(leitura, apuracao, Conteudo(), Escolhas);
    }

    internal AcessoAoCadastro Cadastros() => new(QuemLe(), Reader, Verificador, Processo.Configuracoes, Inicio(), _relogio);

    private LeituraDaPreAnalise PreAnalise() => new(
        new(Substitute.For<IConvocacaoReader>(), Substitute.For<IProcessoSeletivoRepository>(), Substitute.For<IRegistroCodecsEnvelope>()),
        Substitute.For<IPreenchimentoDaConvocacaoRepository>(), _relogio,
        new(Avaliacoes, Substitute.For<IComprovanteDaInscricaoRepository>(),
            new(Substitute.For<IPreenchimentoDaConvocacaoRepository>(), Cifrador)),
        new(Motivos, Cifrador, Substitute.For<IComprovanteDaInscricaoRepository>()), Cadastramento);

    private InicioDaAnaliseDaConvocacao Inicio() => new(_chamadas, Processo.Processos, Processo.Codecs, Processo.Fuso);

    internal AcessoAoConteudoDoCadastro Conteudo() => new(Verificador, Substitute.For<IDecisoesDaRequisicao>());

    internal (LeituraDosCadastros Leitura, ApuracaoDosCadastros Apuracao) LeituraDosEnvios() =>
        (new(Processo.Inscricoes, _convocacoes, Envios), new(Processo.Respostas, Processo.Datas, Processo.Fuso));

    private LeituraDaSituacaoDaBanca SituacaoDaBanca() => new(Processo.Configuracoes,
        new(new LeituraDosCiclosDosItens(_atos, new DeclaracoesDeCicloNovoDasVersoes(Processo.Processos, Processo.Codecs))));

    private ImpedimentosDaDevolucao DaDevolucao() => new(ConferenciaDaDevolucaoDoCenario(), _relogio);

    internal ConferenciaDaDevolucao ConferenciaDaDevolucaoDoCenario() =>
        new(Verificador, SituacaoDaBanca(), new(Processo.Inscricoes), Avaliacoes, Votacoes, Cadastramento);

    internal ConferenciaDoEstadoParaOParecer Conferencia() => new(new(Verificador, Designacoes), new(Avaliacoes, Processo.Configuracoes),
        Avaliacoes, SituacaoDaBanca(), Inicio(),
        new(Processo.Inscricoes), Agenda);

    private ImpedimentosDoParecer DoParecer() => new(Conferencia(), new(Processo.Inscricoes), _relogio);

    // Toda inscrição convocada tem o envio dela.
    private void PrepararOsDocumentos()
    {
        EnvioDaInscricao = Enviar(convocacaoId: null, "INSCRICAO");
        Envios.ListarAsync(default!, default).ReturnsForAnyArgs(_ => new EnviosDasInscricoes([.. _formularios], [.. _comprovantes]));
        Envios.ListarDocumentosAsync(default!, default!, default).ReturnsForAnyArgs(
            chamada => Documentos.Dos(chamada.ArgAt<IReadOnlyCollection<Guid>>(0), chamada.ArgAt<IReadOnlyCollection<Guid>>(1)));
        Processo.Respostas.LerDosEnviosAsync(default!, default!, default).ReturnsForAnyArgs(chamada => chamada
            .Arg<IReadOnlyCollection<RespostasDeEnvios>>().ToDictionary(static envio => envio.Chave,
                envio => Processo.Lida(chamada.Arg<RespostasPedidas>(), _rendaPorEnvio
                    .Where(resposta => envio.PreenchimentoIds.Contains(resposta.Key))
                    .ToDictionary(static _ => CenarioDosDadosAnalisados.RendaDeclarada, static resposta => resposta.Value, StringComparer.Ordinal))));
    }

    internal TimeProvider Relogio => _relogio;

    internal IAtoDoProcessoRepository AtosDoProcesso => _atos;

    internal ProjecaoDosCadastros Projecao() => new(Designacoes, Numeros, Identificacao, new(Reader, Designacoes), _relogio);

    internal QuemLeOsCadastros QuemLe() => new(Verificador, Designacoes, new AutoriaDoAto(_usuario, _relogio));
}
