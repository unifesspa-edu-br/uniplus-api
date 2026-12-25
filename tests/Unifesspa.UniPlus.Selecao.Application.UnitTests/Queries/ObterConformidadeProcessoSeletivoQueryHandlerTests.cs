namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.ProcessosDoPainelDeConformidade;

public sealed class ObterConformidadeProcessoSeletivoQueryHandlerTests
{
    [Fact(DisplayName = "Handle com processo inexistente recusa com o código de processo seletivo não encontrado")]
    public async Task Handle_ProcessoInexistente_RecusaComProcessoNaoEncontrado()
    {
        IProcessoSeletivoRepository repository = Substitute.For<IProcessoSeletivoRepository>();
        repository.ObterComConfiguracaoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((ProcessoSeletivo?)null);

        Result<ConformidadeProcessoSeletivoDto> result = await ServicosNeutros(repository)
            .ConformidadeAsync(new ObterConformidadeProcessoSeletivoQuery(Guid.CreateVersion7()));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
    }

    [Fact(DisplayName = "Handle marca vermelho o tipo de ato único do cronograma que o ato da linhagem, ainda pendente em Publicações, já ocupa")]
    public async Task Handle_TipoUnicoOcupadoPeloRegistroLocal_ItemVermelho()
    {
        ProcessoSeletivo processo = QueDeclaraOTipoUnicoNoCronograma();
        Guid atoDaLinhagem = Guid.CreateVersion7();
        IProcessoSeletivoRepository repository = RepositorioDo(processo);
        repository.ObterAtosCriadoresAsync(processo.Id, Arg.Any<CancellationToken>()).Returns([atoDaLinhagem]);

        ConformidadeProcessoSeletivoDto? result = (await ServicosNeutros(repository)
            .ComAtos(AtosQueRegistramOTipo(atoDaLinhagem, "ATO_UNICO"))
            .ComTiposDeAto(CatalogoQueDeclaraUnico("ATO_UNICO"))
            .ConformidadeAsync(new ObterConformidadeProcessoSeletivoQuery(processo.Id))).Value;

        result!.Itens.Should().Contain(i => i.Codigo == "cronograma_tipo_de_ato_unico_declarado_uma_vez" && !i.Ok);
    }

    [Fact(DisplayName = "Handle com processo sem atendimento nem cronograma devolve os dois pendentes (Etapas não é item incondicional)")]
    public async Task Handle_EtapasSemAtendimento_ChecklistParcial()
    {
        ProcessoSeletivo processo = SoComAsEtapas();
        processo.DefinirProvaPresencial(true, [], 100).IsSuccess.Should().BeTrue();
        ConformidadeProcessoSeletivoDto? result = await ConformidadeAsync(processo);

        result.Should().NotBeNull();
        // Etapa não é item do checklist: um processo sem prova
        // publica sem etapa quando o cronograma é coerente. A asserção é por prefixo do
        // código, e não pela frase que o item tinha, para continuar pegando a reintrodução
        // sob qualquer redação nova. O que continua obrigatório e ainda não satisfeito aqui
        // é atendimento, distribuição, classificação e cronograma de fases.
        // Os itens da escala das etapas existem sempre, mas sem etapa nenhum deles reprova.
        result!.Itens.Where(i => i.Codigo.StartsWith("etapa", StringComparison.Ordinal)).Should().OnlyContain(i => i.Ok);
        result.Itens.Should().Contain(i => i.Codigo == "atendimento_especializado_ausente" && !i.Ok);
        result.Itens.Should().Contain(i => i.Codigo == "cronograma_fases_ausente" && !i.Ok);
    }

    [Fact(DisplayName = "Handle com InscricaoPropria sem fase de coleta NÃO declara o checklist inteiramente verde (regressão do falso verde)")]
    public async Task Handle_InscricaoPropriaSemFaseDeColeta_NaoDeclaraChecklistTodoVerde()
    {
        ProcessoSeletivo processo = DeInscricaoPropriaSemFaseDeColeta();
        CompletarRecurso(processo);

        ConformidadeProcessoSeletivoDto? result = await ConformidadeAsync(processo);

        result.Should().NotBeNull();
        result!.Itens.Should().Contain(
            i => i.Codigo == "cronograma_inscricao_propria_sem_fase_de_coleta" && !i.Ok,
            "a origem é InscricaoPropria e nenhuma fase coleta inscrição — antes da correção este item nem existia, e o checklist devolvia tudo Ok");
        AfirmarQueSoOCronogramaFicouVermelho(result);
        Result<VersaoConfiguracao> publicar = Publicar(processo);
        publicar.IsFailure.Should().BeTrue();
        publicar.Error!.Code.Should().Be("ProcessoSeletivo.InscricaoPropriaSemFaseDeColeta");
    }

    [Fact(DisplayName = "Handle marca não conforme o tipo da exigência sem a proteção aprovada, como a publicação o recusa")]
    public async Task Handle_TipoSemProtecaoAprovada_ItemVermelho()
    {
        TipoDocumentoView tipo = CadastrosVivos.TipoDocumento("LAUDO_MEDICO") with { Protecao = CadastrosVivos.TipoDocumento("LAUDO_MEDICO").Protecao with { Aprovada = false } };
        ProcessoSeletivo processo = QueExigeODocumento("PS painel da proteção", tipo);

        ConformidadeProcessoSeletivoDto? result = (await ServicosNeutros(RepositorioDo(processo)).ComMotivosDeDecisaoDoProcesso(processo)
            .ComTiposDocumento(TiposVivos(tipo))
            .ConformidadeAsync(new ObterConformidadeProcessoSeletivoQuery(processo.Id))).Value;

        result!.Itens.Should().ContainSingle(i => i.Codigo == "ProcessoSeletivo.TipoDocumentoComProtecaoPendente:LAUDO_MEDICO" && !i.Ok);
        result.Itens.Single(static i => i.Codigo.StartsWith("ProcessoSeletivo.TipoDocumentoComProtecaoPendente", StringComparison.Ordinal))
            .Dimensao.Should().Be(DimensaoConformidade.ExigenciasDocumentais);
    }

    [Fact(DisplayName = "O derivado pendente que a exigência comprova é acusado uma só vez, como pendente de aprovação, e não como fora do catálogo")]
    public async Task Handle_DerivadoComprovadoPendente_UmUnicoItemVermelho()
    {
        TipoDocumentoView tipo = CadastrosVivos.TipoDocumento("LAUDO_MEDICO");
        ProcessoSeletivo processo = QueExigeODocumento("PS painel do derivado", tipo, ["RENDA_PER_CAPITA"]);

        ConformidadeProcessoSeletivoDto? result = (await ServicosNeutros(RepositorioDo(processo)).ComMotivosDeDecisaoDoProcesso(processo)
            .ComCatalogoDeDados(CatalogoComDerivadosPendentes("RENDA_PER_CAPITA"))
            .ComTiposDocumento(TiposVivos(tipo))
            .ConformidadeAsync(new ObterConformidadeProcessoSeletivoQuery(processo.Id))).Value;

        result!.Itens.Where(static i => i.Codigo.Contains("Dado", StringComparison.Ordinal) || i.Codigo.Contains("dado", StringComparison.Ordinal))
            .Where(static i => !i.Ok).Select(static i => i.Codigo).Should().Equal("ProcessoSeletivo.DadoComProtecaoPendente:RENDA_PER_CAPITA");
        result.Itens.Single(static i => i.Codigo == "ProcessoSeletivo.DadoComProtecaoPendente:RENDA_PER_CAPITA")
            .Dimensao.Should().Be(DimensaoConformidade.ColetaDeDados);
    }

    [Fact(DisplayName = "Vários dados pendentes saem com códigos distintos, cada um identificando o seu dado")]
    public async Task Handle_VariosDadosPendentes_CodigosDistintos()
    {
        TipoDocumentoView tipo = CadastrosVivos.TipoDocumento("LAUDO_MEDICO");
        ConformidadeProcessoSeletivoDto? result = await ConformidadeComDerivadosPendentesAsync(
            tipo, "RENDA_PER_CAPITA", "FAIXA_ETARIA", "IDADE_DO_CANDIDATO");

        result!.Itens.Where(static i => i.Codigo.StartsWith("ProcessoSeletivo.DadoComProtecaoPendente", StringComparison.Ordinal)).Select(static i => i.Codigo)
            .Should().BeEquivalentTo(
                "ProcessoSeletivo.DadoComProtecaoPendente:FAIXA_ETARIA",
                "ProcessoSeletivo.DadoComProtecaoPendente:IDADE_DO_CANDIDATO",
                "ProcessoSeletivo.DadoComProtecaoPendente:RENDA_PER_CAPITA");
        result.Itens.Select(static i => i.Codigo).Should().OnlyHaveUniqueItems();
    }

    [Fact(DisplayName = "Handle com todos os itens obrigatórios configurados devolve checklist sem pendências, e a publicação aceita (bicondicional)")]
    public async Task Handle_TodosOsItens_SemPendencia()
    {
        ProcessoSeletivo processo = ComTodosOsItensObrigatorios();
        CompletarRecurso(processo);

        ConformidadeProcessoSeletivoDto? result = await ConformidadeAsync(processo);

        result.Should().NotBeNull();
        result!.Itens.Should().OnlyContain(i => i.Ok);
        // A bicondicional exige mais do que "todas as dimensões presentes": o
        // checklist inteiramente verde TEM de significar que Publicar aceita. Fora do escopo
        // estrutural (não afetado aqui): conformidade legal, documento confirmado, tipo de ato.
        Result<VersaoConfiguracao> publicar = Publicar(processo);
        publicar.IsSuccess.Should().BeTrue(publicar.Error?.Message);
    }

    [Fact(DisplayName = "Handle devolve os avisos em lista própria, fora dos itens do checklist")]
    public async Task Handle_DefinitivoRepetido_DevolveAvisoEmListaPropria()
    {
        ConformidadeProcessoSeletivoDto? result = await ConformidadeAsync(ComODefinitivoEmDuasFases());

        AvisoConformidadeDto aviso = result!.Avisos
            .Single(static a => a.Codigo == CodigosDeAvisoDeConformidade.CronogramaTipoDefinitivoEmMaisDeUmLugar);
        aviso.Dimensao.Should().Be(DimensaoConformidade.Cronograma);
        result.Itens.Should().NotContain(i => i.Codigo == CodigosDeAvisoDeConformidade.CronogramaTipoDefinitivoEmMaisDeUmLugar);
    }

    [Fact(DisplayName = "Handle devolve o aviso do recurso decidido por uma só pessoa na lista de avisos, fora dos itens do checklist")]
    public async Task Handle_RecursoDecididoPorUmaPessoa_DevolveAvisoEmListaPropria()
    {
        ConformidadeProcessoSeletivoDto? result = await ConformidadeAsync(ComBancaDeRecursosSemVotacao());

        AvisoConformidadeDto aviso = result!.Avisos.Single(static a => a.Codigo == CodigosDeAvisoDeConformidade.RecursoDecididoPorUmaPessoa);
        aviso.Dimensao.Should().Be(DimensaoConformidade.Cronograma);
        result.Itens.Should().NotContain(i => i.Codigo == CodigosDeAvisoDeConformidade.RecursoDecididoPorUmaPessoa);
    }

    [Fact(DisplayName = "Com versão publicada, o checklist usa a classificação congelada como a retificação: tipo congelado único e desmarcado no catálogo continua vermelho")]
    public async Task Handle_TipoCongeladoUnicoDesmarcadoNoCatalogo_ItemVermelho()
    {
        (ProcessoSeletivo processo, IProcessoSeletivoRepository repository, IRegistroCodecsEnvelope codecs) =
            ProcessoPublicadoCom(
                [ProdutoDaFase.Criar("ATO_X", PapelDaPublicacaoPrevista.Preliminar), ProdutoDaFase.Criar("ATO_X", PapelDaPublicacaoPrevista.Definitivo)],
                new TipoDeAtoCongelado("ATO_X", Nome: "Nome do ato", UnicoPorObjeto: true, EhResultado: true, CongelaConfiguracao: false));

        ConformidadeProcessoSeletivoDto result = await ChecklistAsync(
            processo, repository, codecs, new TipoAtoPublicadoView("ATO_X", "Ato X", false, UnicoPorObjeto: false, false, true));

        result.Itens.Should().Contain(i => i.Codigo == "cronograma_tipo_de_ato_unico_declarado_uma_vez" && !i.Ok);
    }

    [Fact(DisplayName = "Com versão publicada, o checklist usa a classificação congelada como a retificação: tipo congelado não congelante e marcado congelante no catálogo continua verde")]
    public async Task Handle_TipoCongeladoComumMarcadoCongelanteNoCatalogo_ItemVerde()
    {
        (ProcessoSeletivo processo, IProcessoSeletivoRepository repository, IRegistroCodecsEnvelope codecs) =
            ProcessoPublicadoCom(
                [ProdutoDaFase.Criar("ATO_X", PapelDaPublicacaoPrevista.Definitivo)],
                new TipoDeAtoCongelado("ATO_X", Nome: "Nome do ato", UnicoPorObjeto: false, EhResultado: true, CongelaConfiguracao: false));

        ConformidadeProcessoSeletivoDto result = await ChecklistAsync(
            processo, repository, codecs, new TipoAtoPublicadoView("ATO_X", "Ato X", CongelaConfiguracao: true, false, false, true));

        result.Itens.Should().Contain(i => i.Codigo == "cronograma_tipo_que_congela_nao_eh_resultado" && i.Ok);
    }

    [Fact(DisplayName = "Com versão publicada que o codec não lê, o checklist mostra a pendência em vez de avaliar pelo catálogo de hoje")]
    public async Task Handle_VersaoPublicadaIlegivel_ItemVermelho()
    {
        (ProcessoSeletivo processo, IProcessoSeletivoRepository repository, IRegistroCodecsEnvelope codecs) =
            ProcessoPublicadoCom(
                [ProdutoDaFase.Criar("ATO_X", PapelDaPublicacaoPrevista.Definitivo)],
                new TipoDeAtoCongelado("ATO_X", Nome: "Nome do ato", UnicoPorObjeto: false, EhResultado: true, CongelaConfiguracao: false));
        codecs.Reidratar(Arg.Any<VersaoConfiguracao>()).Returns(
            Result<EnvelopeReidratado>.Failure(new DomainError("Envelope.SchemaNaoSuportado", "A versão do envelope não é suportada.")));

        ConformidadeProcessoSeletivoDto result = await ChecklistAsync(
            processo, repository, codecs, new TipoAtoPublicadoView("ATO_X", "Ato X", false, false, false, true));

        result.Itens.Should().Contain(i =>
            i.Codigo == AvaliacaoDaConformidade.CodigoDaVersaoPublicadaIlegivel
            && !i.Ok
            && i.Mensagem == "A versão do envelope não é suportada.");
    }

    [Theory(DisplayName = "O item do gatilho da exigência fica pendente quando a condição cita dado que o processo não coleta, e cumprido quando o dado é conhecido")]
    [InlineData("DADO_QUE_O_PROCESSO_NAO_COLETA", false)]
    [InlineData("CPF", true)]
    public async Task Handle_GatilhoDaExigencia_ItemDosDadosConhecidos(string dadoDoGatilho, bool cumprido)
    {
        TipoDocumentoView tipo = CadastrosVivos.TipoDocumento("LAUDO_MEDICO");
        ProcessoSeletivo processo = QueExigeODocumento("PS painel do gatilho", tipo, dadoDoGatilho: dadoDoGatilho);

        ConformidadeProcessoSeletivoDto? result = (await ServicosNeutros(RepositorioDo(processo)).ComMotivosDeDecisaoDoProcesso(processo)
            .ComCatalogoDeDados(CatalogoComODadoNaFaseDoProcesso("CPF"))
            .ComTiposDocumento(TiposVivos(tipo))
            .ConformidadeAsync(new ObterConformidadeProcessoSeletivoQuery(processo.Id))).Value;

        result!.Itens.Should().ContainSingle(i => i.Codigo == AvaliacaoDaConformidade.CodigoDoItemDosGatilhos).Which.Ok.Should().Be(cumprido);
    }

    private static void CompletarRecurso(ProcessoSeletivo processo)
    {
        FaseCronograma fase = processo.CronogramaFases[0];
        RegraRecursoFase recurso = HomologacaoDasInscricoesDeTeste.RegraDeRecurso(fase.RegraRecurso!.ProdutoAncoraId,
            RegrasDoCatalogoDeTeste.PrazoContadoDaPublicacaoDoAto.Referencia(), RegrasDoCatalogoDeTeste.Recorrecao.Referencia(),
            HomologacaoDasInscricoesDeTeste.FormularioDoRecurso);
        FaseCronograma alterada = ComRegraDeRecurso(fase, recurso);
        ConferenciasDasBancasPorChave conferencias = new(alterada.BancasRequeridas.Select(static banca =>
            new ConferenciaDaBancaDeclarada(banca.Chave, [ModalidadeDaConvocacaoCopiada.Criar("AC", CadastrosVivos.IdentidadeDe("AC"))], [])));
        processo.DefinirCronogramaFases([alterada], [], conferencias).IsSuccess.Should().BeTrue();
        processo.DefinirAlgoritmoContagemPrazo(RegrasDoCatalogoDeTeste.AvancaDataUtil.Referencia()).IsSuccess.Should().BeTrue();
        FormularioDoRecursoDeTeste.Definir(processo, fase.Id);
    }

    private static FaseCronograma ComRegraDeRecurso(FaseCronograma fase, RegraRecursoFase recurso) =>
        FaseCronograma.Reidratar(fase.Chave, fase.Id,
            OrigensDoTipoDeFaseDeTeste.Da(fase.TipoFaseOrigemId, fase.Codigo, fase.OrigemData, fase.AgrupaEtapas,
                fase.PermitePedidoDeReenvio, fase.ColetaInscricao, fase.ColetaSolicitacaoIsencao).ComNome(fase.TipoFaseNome),
            new(fase.Ordem, fase.Inicio, fase.Fim, fase.UnidadeResponsavel),
            new([.. fase.Produtos], recurso, [.. fase.TiposDeDecisao.Select(static tipo => tipo.Codigo())], fase.RegraDeHomologacao),
            [.. fase.BancasRequeridas]);

    private static async Task<ConformidadeProcessoSeletivoDto?> ConformidadeAsync(ProcessoSeletivo processo) =>
        (await ServicosNeutros(RepositorioDo(processo)).ComTiposDeAto(CatalogoDoProcesso(processo)).ComMotivosDeDecisaoDoProcesso(processo).ConformidadeAsync(new ObterConformidadeProcessoSeletivoQuery(processo.Id))).Value;

    private static void AfirmarQueSoOCronogramaFicouVermelho(ConformidadeProcessoSeletivoDto result) =>
        // O processo também não tem formulário de inscrição, e os itens do formulário ficam fora da
        // razão que este teste isola.
        result.Itens.Where(static i => !i.Codigo.StartsWith("formulario_", StringComparison.Ordinal)).Should().ContainSingle(i => !i.Ok,
            "isolar a asserção: só esta razão deveria estar vermelha neste estado — as outras três razões do cronograma e os demais gates estão satisfeitos");

    private static IAtoDoProcessoRepository AtosQueRegistramOTipo(Guid atoDaLinhagem, string tipoCodigo)
    {
        IAtoDoProcessoRepository atos = Substitute.For<IAtoDoProcessoRepository>();
        atos.ListarTiposDosAtosAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == atoDaLinhagem), Arg.Any<CancellationToken>())
            .Returns([tipoCodigo]);

        return atos;
    }

    private static ITipoAtoPublicadoReader CatalogoQueDeclaraUnico(string tipoCodigo)
    {
        ITipoAtoPublicadoReader catalogo = Substitute.For<ITipoAtoPublicadoReader>();
        catalogo.ListarVigentesAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns([new TipoAtoPublicadoView(tipoCodigo, "Ato único", true, true, false, false)]);

        return catalogo;
    }

    private static ITipoDocumentoReader TiposVivos(TipoDocumentoView tipo)
    {
        ITipoDocumentoReader tipos = Substitute.For<ITipoDocumentoReader>();
        tipos.ListarVivosAsync(Arg.Any<CancellationToken>()).Returns([tipo]);

        return tipos;
    }

    private static async Task<ConformidadeProcessoSeletivoDto?> ConformidadeComDerivadosPendentesAsync(TipoDocumentoView tipo, params string[] dados)
    {
        ProcessoSeletivo processo = QueExigeODocumento("PS painel dos dados", tipo, dados);

        return (await ServicosNeutros(RepositorioDo(processo)).ComMotivosDeDecisaoDoProcesso(processo)
            .ComCatalogoDeDados(CatalogoComDerivadosPendentes(dados))
            .ComTiposDocumento(TiposVivos(tipo))
            .ConformidadeAsync(new ObterConformidadeProcessoSeletivoQuery(processo.Id))).Value;
    }

    private static IDadoCandidatoReader CatalogoComODadoNaFaseDoProcesso(string codigo)
    {
        IDadoCandidatoReader catalogo = Substitute.For<IDadoCandidatoReader>();
        catalogo.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com(
            CatalogoDoConjuntoBasico.Dados.Select(dado => dado.Codigo == codigo ? dado with { PontoResolucao = "RESULTADO_FINAL" } : dado)));

        return catalogo;
    }

    private static IDadoCandidatoReader CatalogoComDerivadosPendentes(params string[] codigos)
    {
        IDadoCandidatoReader catalogo = Substitute.For<IDadoCandidatoReader>();
        catalogo.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com((IReadOnlyList<DadoCandidatoView>)[
            .. codigos.Select(codigo => CatalogoDoConjuntoBasico.Dados[0] with { Codigo = codigo, Origem = CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), ProtecaoAprovada = false })]));

        return catalogo;
    }

    private static ITipoAtoPublicadoReader CatalogoDoProcesso(ProcessoSeletivo processo)
    {
        ITipoAtoPublicadoReader catalogo = Substitute.For<ITipoAtoPublicadoReader>();
        TiposDeAtoUnicosPorObjeto classificacoes = TiposDeAtoUnicosDeTeste.Do(processo);
        TipoAtoPublicadoView[] tipos = [.. TiposDeAtoDoCronograma.DeclaracoesDeAtos(processo.Declaracao())
            .Select(static ato => ato.AtoCodigo).Distinct(StringComparer.Ordinal)
            .Select(codigo => new TipoAtoPublicadoView(codigo, "Ato de teste", false, false, false, classificacoes.ClassificacaoDe(codigo)!.EhResultado))];
        catalogo.ListarVigentesAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>()).Returns(tipos);
        return catalogo;
    }

    private static ServicosDoCongelamentoDeTeste ServicosNeutros(IProcessoSeletivoRepository repositorio) =>
        new ServicosDoCongelamentoDeTeste()
            .ComRepositorio(repositorio)
            .ComTiposDeAto(Substitute.For<ITipoAtoPublicadoReader>())
            .ComTiposDocumento(Substitute.For<ITipoDocumentoReader>())
            .ComCodecs(Substitute.For<IRegistroCodecsEnvelope>())
            .ComRelogio(TimeProvider.System);

    private static Task<Result<ConformidadeProcessoSeletivoDto>> ChecklistAsyncBruto(
        ProcessoSeletivo processo, IProcessoSeletivoRepository repository, IRegistroCodecsEnvelope codecs, TipoAtoPublicadoView hoje)
    {
        ITipoAtoPublicadoReader catalogo = Substitute.For<ITipoAtoPublicadoReader>();
        catalogo.ListarVigentesAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(chamada => chamada.Arg<IReadOnlyCollection<string>>().Contains(hoje.Codigo) ? [hoje] : []);
        return ServicosNeutros(repository)
            .ComTiposDeAto(catalogo)
            .ComCodecs(codecs)
            .ConformidadeAsync(new ObterConformidadeProcessoSeletivoQuery(processo.Id));
    }

    private static async Task<ConformidadeProcessoSeletivoDto> ChecklistAsync(
        ProcessoSeletivo processo, IProcessoSeletivoRepository repository, IRegistroCodecsEnvelope codecs, TipoAtoPublicadoView hoje) =>
        (await ChecklistAsyncBruto(processo, repository, codecs, hoje)).Value!;

    private static FaseCronograma FaseDeClassificacaoQuePublica(ProdutoDaFase[] produtos) => FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            Guid.CreateVersion7(), "CLASSIFICACAO", OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(1, Inicio: null, Fim: null, UnidadeResponsavel: UnidadesDeTeste.Ceps),
        HomologacaoDasInscricoesDeTeste.PublicacoesDaFaseQueHomologa(produtos, resultado: produtos[0].AtoCodigo),
        bancasRequeridas: [BancasDeTeste.DaHomologacaoDasInscricoesDaFase()]).Value!;

    /// <summary>
    /// Processo com o cronograma pedido, cuja versão publicada congelou a classificação dada. O processo vivo
    /// declara o mesmo cronograma que a versão publicada.
    /// </summary>
    private static (ProcessoSeletivo Processo, IProcessoSeletivoRepository Repositorio, IRegistroCodecsEnvelope Codecs) ProcessoPublicadoCom(
        ProdutoDaFase[] produtos, TipoDeAtoCongelado congelado)
    {
        ProcessoSeletivo processo = ProcessoSeletivo.Criar("PS 2026 — SiSU", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.ImportacaoExterna, Guid.NewGuid(), Unifesspa.UniPlus.Selecao.Domain.ValueObjects.UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!, LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, identificadorLegivel: IdentificadoresDeTeste.Novo());
        processo.DefinirCronogramaFases(
            [FaseDeClassificacaoQuePublica(produtos)],
            [], new([])).IsSuccess.Should().BeTrue();

        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(
            processo.Id, new DocumentoCongelado([1], "0.0.42", "canonical-json/sha256@v1", new string('a', 64)),
            Guid.CreateVersion7(), "sub", DateTimeOffset.UnixEpoch);
        IProcessoSeletivoRepository repository = Substitute.For<IProcessoSeletivoRepository>();
        repository.ObterComConfiguracaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);
        repository.ObterVersaoAtualAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(versao);
        IRegistroCodecsEnvelope codecs = CodecsQueReidratamO(processo, versao, congelado);
        return (processo, repository, codecs);
    }

    private static IRegistroCodecsEnvelope CodecsQueReidratamO(ProcessoSeletivo processo, VersaoConfiguracao versao, TipoDeAtoCongelado congelado)
    {
        IRegistroCodecsEnvelope codecs = Substitute.For<IRegistroCodecsEnvelope>();
        codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(EnvelopeDo(processo, congelado)));
        return codecs;
    }

    private static EnvelopeReidratado EnvelopeDo(ProcessoSeletivo processo, TipoDeAtoCongelado congelado) =>
        new(new ConfiguracaoPublicada(
            new CronogramaDeclarado(ConfiguracaoPublicadaDeTeste.Localidade, null, [.. processo.CronogramaFases]),
            new AvaliacaoDeclarada([.. processo.Etapas], [.. processo.CriteriosDesempate], ClassificacaoImportada()),
            new VagasDeclaradas([.. processo.DistribuicaoVagas], new(1, false), processo.Fada is not null,
                processo.Fada, null, AtendimentoEspecializado.Criar([], [], []).Value!, null),
            new ExigenciasDeclaradas([.. processo.DocumentosExigidos], []),
            new ColetaDeclarada([], [], [], [],
                [], [], null),
            new DivulgacaoETaxaDeclaradas(null, null), null),
            DadosEdital.Criar("001/2027", DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddDays(30), Guid.CreateVersion7()).Value!,
            new string('a', 64), "America/Sao_Paulo", retificacao: null, conformidade: null,
            new DadosDeCatalogoDaConfiguracaoPublicada(TiposDeAtoCongelados: new Dictionary<string, TipoDeAtoCongelado>(StringComparer.Ordinal) { [congelado.Codigo] = congelado }));

    private static ConfiguracaoClassificacao ClassificacaoImportada() =>
        ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
        {
            RegraCalculo = RegrasDoCatalogoDeTeste.ClassificacaoImportada.Referencia(),
            RegraOrdemAlocacao = RegrasDoCatalogoDeTeste.PrimeiraOpcaoPrioritaria.Referencia(),
        }).Value!;
}
