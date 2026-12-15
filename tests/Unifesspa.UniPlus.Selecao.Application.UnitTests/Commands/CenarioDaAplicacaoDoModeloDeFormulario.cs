namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Um processo, o catálogo de dados e os leitores que o handler de aplicação do modelo de formulário consulta.
/// Os testes descrevem o que o catálogo e o modelo têm; a chamada ao handler fica toda aqui, de modo que uma
/// mudança de assinatura dele se faz num lugar só.
/// </summary>
internal sealed class CenarioDaAplicacaoDoModeloDeFormulario
{
    private readonly IProcessoSeletivoRepository _repository = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IModeloFormularioReader _modelos = Substitute.For<IModeloFormularioReader>();
    private readonly ITipoDocumentoReader _tiposDocumento = Substitute.For<ITipoDocumentoReader>();

    public CenarioDaAplicacaoDoModeloDeFormulario()
    {
        _repository.ObterParaMutacaoAsync(Processo.Id, Arg.Any<CancellationToken>()).Returns(Processo);
        Dados.ListarAsync(Arg.Any<CancellationToken>()).Returns(_ => CatalogoDoConjuntoBasico.Com(Catalogo));
        Dados.ListarRegrasPadraoAsync(Arg.Any<CancellationToken>()).Returns(new Dictionary<string, IReadOnlyList<RegraDerivacao>>(StringComparer.Ordinal)
        {
            ["PERFIL"] = [RegraDerivacao.Criar(Quando("QUILOMBOLA", true), "A").Value!],
            ["FLAG"] = [RegraDerivacao.CriarBooleana(Quando("QUILOMBOLA", true))],
            ["COTISTA"] = [RegraDerivacao.Criar(
                PredicadoDnf.CriarDeCondicoesAgrupadas([(0, CondicaoDnf.Criar("MODALIDADE", Operador.AlgumDe, JsonSerializer.SerializeToElement(new[] { "AC" })).Value!)]).Value!,
                "SIM").Value!],
        });
        Termos.ListarVersoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([]);
        Processo.DefinirCronogramaFases([FaseDoCronograma("INSCRICAO", 1, coletaInscricao: true), FaseDoCronograma("HABILITACAO", 2, coletaInscricao: false)], [], new([]))
            .IsSuccess.Should().BeTrue();
    }

    // Os formulários nascem ligados à fase do papel: o obrigatório sem fase não conta como da inscrição.
    private static FaseCronograma FaseDoCronograma(string codigo, int ordem, bool coletaInscricao) =>
        FaseCronograma.Criar(ChaveLocal.Criar("fase").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(
                origemId: Guid.CreateVersion7(), codigo: codigo, origemData: OrigemDataFase.NoEdital, agrupaEtapas: false,
                permitePedidoDeReenvio: false, coletaInscricao: coletaInscricao, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(
                Ordem: ordem, Inicio: new DateTimeOffset(2026, 2, ordem, 0, 0, 0, TimeSpan.Zero), Fim: new DateTimeOffset(2026, 3, ordem, 0, 0, 0, TimeSpan.Zero), UnidadeResponsavel: UnidadesDeTeste.Ceps),
            new PublicacoesDaFase(Produtos: [], RegraRecurso: null),
            bancasRequeridas: []).Value!;

    public ProcessoSeletivo Processo { get; } = ProcessoSeletivo.Criar(
        "PS Modelo", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.ImportacaoExterna, Guid.NewGuid(),
        UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
        LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadoresDeTeste.Novo());

    public IModeloFormularioReader Modelos => _modelos;

    public IDadoCandidatoReader Dados { get; } = Substitute.For<IDadoCandidatoReader>();

    public ITermoConsentimentoReader Termos { get; } = Substitute.For<ITermoConsentimentoReader>();

    public IModalidadeReader Modalidades { get; } = Substitute.For<IModalidadeReader>();

    public IUnitOfWork UnitOfWork { get; } = Substitute.For<IUnitOfWork>();

    public List<DadoCandidatoView> Catalogo { get; } =
    [
        Declarado("QUILOMBOLA"),
        Declarado("CERTIFICADO"),
        Declarado("DATA_NASCIMENTO") with { Dominio = CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Data) },
        Declarado("DECLARA_IRPF_MEMBRO_FAMILIA") with { Escopo = CodigoComRotulo<EscopoDado>.De(CatalogoDe<EscopoDado>.Obter("MEMBRO_GRUPO")) },
        Declarado("SOB_GUARDA_MEMBRO_FAMILIA") with { Escopo = CodigoComRotulo<EscopoDado>.De(CatalogoDe<EscopoDado>.Obter("MEMBRO_GRUPO")), Ativo = false },
        Declarado("BAIXA_RENDA") with { Ativo = false },
        new(Guid.CreateVersion7(), "COR_RACA", "Cor ou raça", "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Declarado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico), ["PRETA", "AMARELA", "INDIGENA"], "INSCRICAO",
            "CAMPO_FORMULARIO:COR_RACA", [new("PRETA", "Preta", 0, true), new("AMARELA", "Amarela", 1, false), new("INDIGENA", "Indígena", 2, false)], CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.Catalogo), Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true) { Dependencias = [] },
        new(Guid.CreateVersion7(), "PERFIL", "Perfil", "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.VariosValores), ["A", "B"], "INSCRICAO",
            "REGRA_DE_CALCULO:PERFIL", [new("A", "A", 0, true), new("B", "B", 1, true)], CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.Catalogo), Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true) { Dependencias = [] },
        new(Guid.CreateVersion7(), "FLAG", "Flag", "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.SimOuNao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico), null, "INSCRICAO", "REGRA_DE_CALCULO:FLAG", null, null, Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true) { Dependencias = [] },
        new(Guid.CreateVersion7(), "FLAG_SEM_REGRA", "Flag sem regra", "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.SimOuNao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico), null, "INSCRICAO",
            "REGRA_DE_CALCULO:FLAG_SEM_REGRA", null, null, Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true) { Dependencias = [] },
        new(Guid.CreateVersion7(), "COTISTA", "Cotista", "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.VariosValores), ["SIM"], "INSCRICAO",
            "REGRA_DE_CALCULO:COTISTA", [new("SIM", "Sim", 0, true)], CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.Catalogo), Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true) { Dependencias = [] },
        new(Guid.CreateVersion7(), "SEM_REGRA", "Sem regra", "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.VariosValores), ["X"], "INSCRICAO",
            "REGRA_DE_CALCULO:SEM_REGRA", [new("X", "X", 0, true)], CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.Catalogo), Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true) { Dependencias = [] },
        new(Guid.CreateVersion7(), "MODALIDADE", "Modalidade", "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.VariosValores), null, "INSCRICAO",
            "REGRA_DE_CALCULO:MODALIDADE", null, CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.Modalidade), Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true) { Dependencias = [] },
        Declarado("RENDA_PER_CAPITA") with { Nome = "Renda por pessoa da família", Origem = CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), Binding = "ATRIBUTO_CANDIDATO:RENDA_PER_CAPITA" },
        new(Guid.CreateVersion7(), "FAIXA_ETARIA", "Faixa etária", "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Numerico), CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico), null, "INSCRICAO",
            "ATRIBUTO_CANDIDATO:FAIXA_ETARIA", null, null, Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true) { Dependencias = [] },
    ];

    public static ModeloFormularioView Modelo(
        PapelDoFormularioDeTeste papel,
        IReadOnlyList<DadoColetadoInput> itens,
        IReadOnlyList<TermoExigidoInput>? termos = null,
        IReadOnlyList<string>? pressupostos = null,
        IReadOnlyList<GrupoColetadoInput>? grupos = null,
        ConjuntoDeDocumentosDoModeloInput? documentos = null) =>
        new(Guid.NewGuid(), "MODELO", "Modelo", null, DeclaracaoDoPapel(papel), null, true,
            new ConteudoDoModeloInput(
                [
                    EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS").ComTitulo("Dados").Construir(),
                    EntradaDaPaginaDoFormularioDeTeste.BlocoDeSistema("REVISAO", 1, "REVISAO_E_ACEITE").ComTitulo("Revisão").Construir(),
                ],
                itens, termos ?? [], pressupostos ?? [], grupos ?? [], "Formulário", documentos));

    // O modelo declara o que serve e se é obrigatório; a aplicação não o lê, porque o formulário que recebe a cópia já existe no processo.
    private static DeclaracaoDoFormulario DeclaracaoDoPapel(PapelDoFormularioDeTeste papel) =>
        new(ServeAFaseDeInscricao: papel == PapelDoFormularioDeTeste.Inscricao, Obrigatorio: papel != PapelDoFormularioDeTeste.IsencaoTaxa);

    public static ModeloFormularioView ModeloComDocumentos(params DocumentoExigidoDoModeloInput[] documentos) =>
        ModeloComConjunto(ConjuntoDeDocumentosDoModeloBuilder.SoDocumentos(documentos));

    public static ModeloFormularioView ModeloComConjunto(ConjuntoDeDocumentosDoModeloInput conjunto) =>
        Modelo(
            PapelDoFormularioDeTeste.Inscricao,
            [.. ConjuntoBasicoDaInscricao.Itens, Item("SOLICITA_ATENDIMENTO_ESPECIALIZADO", 100), Item("CONDICAO_ATENDIMENTO", 101, "ESCOLHA_MULTIPLA")],
            documentos: conjunto);

    public static DocumentoExigidoDoModeloInput DocumentoDoModelo(string tipo, string condicao) =>
        new("INSCRICAO", tipo, new IndeferimentoDoDocumentoDoModeloInput(false, "RETIRA_O_ACRESCIMO", []), [[
                new CondicaoPrecondicaoInput("SOLICITA_ATENDIMENTO_ESPECIALIZADO", "IGUAL", JsonSerializer.SerializeToElement(true)),
                new CondicaoPrecondicaoInput("CONDICAO_ATENDIMENTO", "IGUAL", JsonSerializer.SerializeToElement(condicao)),
            ]]);

    public static GrupoColetadoInput Composicao(params DadoColetadoInput[] campos) =>
        EntradaDoGrupoColetadoDeTeste.Compondo("COMPOSICAO_FAMILIAR", 1).ComRotulo("Composição familiar").NaSecao("DADOS")
            .ComOcorrencias(1, 10).ComObrigatoriedade("SEMPRE").ComCampos(campos).Construir();

    public static DadoColetadoInput Campo(string dado, int ordem) => EntradaDoDadoColetadoDeTeste.Coletando(dado, ordem).Construir();

    public static DadoColetadoInput Item(string dado, int ordem, string tipo = "SIM_OU_NAO") => Montar(dado, ordem, tipo).Construir();

    /// <summary>O item na seção <c>DADOS</c>, ainda sem fechar, para o teste que lhe dá regras ou apresentação.</summary>
    public static EntradaDoDadoColetadoDeTeste Montar(string dado, int ordem, string tipo = "SIM_OU_NAO") =>
        EntradaDoDadoColetadoDeTeste.Coletando(dado, ordem).DoTipo(tipo).NaSecao("DADOS");

    public static DadoColetadoInput ItemQueCita(DadoColetadoInput item, string dado, string operador, object valor) =>
        item with { Regras = item.Regras! with { Exibicao = [[new CondicaoPrecondicaoInput(dado, operador, JsonSerializer.SerializeToElement(valor))]] } };

    public static DadoColetado DadoBooleanoJaColetado(string codigo, string rotulo) =>
        DadoColetadoDeTeste.Coletando(codigo, 0).ComRotulo(rotulo).ComObrigatoriedade(Obrigatoriedade.Sempre).Construir();

    public static DadoCandidatoView Declarado(string codigo) =>
        new(Guid.CreateVersion7(), codigo, codigo, "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.SimOuNao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Declarado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico), null, "INSCRICAO", $"CAMPO_FORMULARIO:{codigo}", null, null, Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true) { Dependencias = [] };

    public static PredicadoDnf Quando(string dado, object valor) =>
        PredicadoDnf.CriarDeCondicoesAgrupadas([(0, CondicaoDnf.Criar(dado, Operador.Igual, JsonSerializer.SerializeToElement(valor)).Value!)]).Value!;

    public static ModalidadeSelecionada Ofertada(string codigo, NaturezaLegalModalidade natureza, PredicadoDnf regra) =>
        ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da(codigo, natureza, natureza == NaturezaLegalModalidade.Ampla ? ComposicaoVagasModalidade.RestanteDasVagasOfertadas : ComposicaoVagasModalidade.SuplementarAoTotal) with { RegraRemanejamento = natureza == NaturezaLegalModalidade.CotaReservada ? RegraRemanejamentoModalidade.SegueOrdemDeRemanejamento : null, RegraDeAplicabilidade = regra, BaseLegal = "base legal" }, 10).Value!;

    /// <summary>O cronograma do processo com as fases dos códigos; só a de inscrição coleta inscrição. Devolve a primeira.</summary>
    public FaseCronograma FaseDoCronograma(params string[] codigos) => FasesDoCronograma(static codigo => codigo == "INSCRICAO", codigos);

    /// <summary>O cronograma do processo com as fases dos códigos, todas coletando inscrição. Devolve a primeira.</summary>
    public FaseCronograma FasesQueColetamInscricao(params string[] codigos) => FasesDoCronograma(static _ => true, codigos);

    private FaseCronograma FasesDoCronograma(Func<string, bool> coletaInscricao, string[] codigos)
    {
        FaseCronograma[] fases =
        [
            .. codigos.Select((codigo, i) => FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
                OrigensDoTipoDeFaseDeTeste.Da(
                    Guid.CreateVersion7(), codigo, OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: coletaInscricao(codigo),
                    coletaSolicitacaoIsencao: false),
                new DecisoesDeCronogramaDaFase(i + 1, Inicio: null, Fim: null, UnidadeResponsavel: UnidadesDeTeste.Ceps),
                new PublicacoesDaFase(Produtos: [], RegraRecurso: null),
                bancasRequeridas: []).Value!),
        ];
        Processo.DefinirCronogramaFases(fases, [], new([])).IsSuccess.Should().BeTrue();
        return fases[0];
    }

    public void DeclararAtendimentoEspecializado(IReadOnlyList<string>? formatosDoTipo = null, long tamanhoDoTipo = 10_485_760)
    {
        Catalogo.Add(Declarado("SOLICITA_ATENDIMENTO_ESPECIALIZADO"));
        Catalogo.Add(new DadoCandidatoView(Guid.CreateVersion7(), "CONDICAO_ATENDIMENTO", "Condição", "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Declarado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.VariosValores), ["PCD", "LACTANTE"], "INSCRICAO",
            "CAMPO_FORMULARIO:CONDICAO_ATENDIMENTO", [new("PCD", "PcD", 0, true), new("LACTANTE", "Lactante", 1, true)], CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.Catalogo), Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
        { Dependencias = [] });
        List<TipoDocumentoView> tipos = [.. new[] { "LAUDO_MEDICO", "CERTIDAO_NASCIMENTO" }.Select(static codigo => new TipoDocumentoView(Guid.CreateVersion7(), codigo, codigo, "SAUDE", new(ClassificacaoDeProtecao.Pessoal, "Comprovação documental do candidato.", "CUMPRIMENTO_OBRIGACAO_LEGAL", true), new([new("PDF", "PDF")], 10_485_760)))];
        if (formatosDoTipo is not null)
        {
            tipos[0] = tipos[0] with { PadraoDeArquivo = new([.. formatosDoTipo.Select(static codigo => new FormatoDoTipoView(codigo, codigo switch { "DOCX" => "Documento Word", "ODT" => "Documento OpenDocument", _ => codigo }))], tamanhoDoTipo) };
        }

        _tiposDocumento.ObterVivoPorCodigoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(call => tipos.Single(t => t.Codigo == call.Arg<string>()));
        _tiposDocumento.ObterPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(call => tipos.Single(t => t.Id == call.Arg<Guid>()));
    }

    public void SemTipoDeDocumento(string codigo) =>
        _tiposDocumento.ObterVivoPorCodigoAsync(codigo, Arg.Any<CancellationToken>()).Returns((TipoDocumentoView?)null);

    public void Ofertar(params ModalidadeSelecionada[] modalidades)
    {
        DeclararDadosDaOpcaoPelasCotas();
        Result resultado = AlterarOferta(modalidades);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    public Result AlterarOferta(params ModalidadeSelecionada[] modalidades) =>
        Processo.DefinirDistribuicaoVagas(
            [DistribuicaoDeVagasCom(modalidades)], DadosDeModalidadeDeTeste.DoCatalogo);

    /// <summary>Aplica o modelo ao formulário de inscrição, criado antes quando o processo não o tem.</summary>
    public Task<Result<AplicacaoDeModeloDto>> AplicarAsync(ModeloFormularioView modelo) =>
        AplicarAsync(PapelDoFormularioDeTeste.Inscricao, modelo);

    /// <summary>Aplica o modelo ao formulário que cumpre o papel dado, criado antes quando o processo não o tem.</summary>
    public Task<Result<AplicacaoDeModeloDto>> AplicarAsync(PapelDoFormularioDeTeste papel, ModeloFormularioView modelo)
    {
        _modelos.ObterAsync(modelo.Id, Arg.Any<CancellationToken>()).Returns(modelo);
        FormularioDeTeste.GarantirFormulario(Processo, papel);
        return AplicarAsync(modelo.Id, papel.Codigo());
    }

    /// <summary>Aplica o modelo ao formulário de inscrição, criado antes quando o processo não o tem.</summary>
    public Task<Result<AplicacaoDeModeloDto>> AplicarAsync(Guid modeloId)
    {
        FormularioDeTeste.GarantirFormulario(Processo, PapelDoFormularioDeTeste.Inscricao);
        return AplicarAsync(modeloId, PapelDoFormularioDeTeste.Inscricao.Codigo());
    }

    /// <summary>Aplica o modelo ao formulário do código, que pode não existir no processo.</summary>
    public Task<Result<AplicacaoDeModeloDto>> AplicarAsync(Guid modeloId, string? formularioCodigo) =>
        AplicarAoProcessoAsync(Processo.Id, modeloId, formularioCodigo);

    /// <summary>Aplica o modelo a um processo que o repositório não conhece.</summary>
    public Task<Result<AplicacaoDeModeloDto>> AplicarAoProcessoInexistenteAsync(Guid modeloId) =>
        AplicarAoProcessoAsync(Guid.CreateVersion7(), modeloId, PapelDoFormularioDeTeste.Inscricao.Codigo());

    /// <summary>Aplica o modelo a um processo já publicado, que o repositório devolve para edição.</summary>
    public Task<Result<AplicacaoDeModeloDto>> AplicarAoProcessoPublicadoAsync(Guid modeloId)
    {
        ProcessoSeletivo publicado = ApoioDaCascataDeRemanejamento.NovoProcessoPublicado();
        _repository.ObterParaMutacaoAsync(publicado.Id, Arg.Any<CancellationToken>()).Returns(publicado);
        return AplicarAoProcessoAsync(publicado.Id, modeloId, PapelDoFormularioDeTeste.Inscricao.Codigo());
    }

    /// <summary>Aplica ao formulário do código um pedido que não traz o modelo.</summary>
    public Task<Result<AplicacaoDeModeloDto>> AplicarSemModeloAsync(string? formularioCodigo) =>
        AplicarAoProcessoAsync(Processo.Id, null, formularioCodigo);

    private Task<Result<AplicacaoDeModeloDto>> AplicarAoProcessoAsync(Guid processoId, Guid? modeloId, string? formularioCodigo) =>
        AplicarModeloFormularioCommandHandler.Handle(
            new AplicarModeloFormularioCommand(processoId, modeloId, formularioCodigo),
            _repository,
            _modelos,
            new CadastrosDaAplicacaoDoModelo(Dados, Termos, Modalidades, new CadastrosDosDocumentosExigidos(_tiposDocumento, Dados, Modalidades)),
            UnitOfWork,
            CancellationToken.None);

    private static DadoCandidatoView DerivadoBooleano(string codigo, string rotulo) =>
        new(Guid.CreateVersion7(), codigo, rotulo, "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.SimOuNao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico), null, "INSCRICAO",
            $"REGRA_DE_CALCULO:{codigo}", null, null, Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
        { Dependencias = [] };

    private static ConfiguracaoDistribuicaoVagas DistribuicaoDeVagasCom(ModalidadeSelecionada[] modalidades) =>
        ConfiguracaoDistribuicaoVagas.Criar(Guid.CreateVersion7(),
            new DistribuicaoDeVagasDeclarada { VagasOfertadasBase = 10 * modalidades.Length, PercentualDaReservaLegal = 1m, RegraDeDistribuicao = RegrasDoCatalogoDeTeste.DistribuicaoInstitucional.Referencia(), Modalidades = modalidades },
            new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;

    private void DeclararDadosDaOpcaoPelasCotas()
    {
        Catalogo.Add(DerivadoBooleano(OpcaoPelasCotasDaLei.Dado, "Optou"));
        Catalogo.Add(DerivadoBooleano(OrigemEscolar.DadoEgresso, "Egresso"));
        Catalogo.Add(Declarado(OpcaoPelasCotasDaLei.DadoConcorrerEscolaPublica));
        Dados.ListarRegrasPadraoAsync(Arg.Any<CancellationToken>()).Returns(new Dictionary<string, IReadOnlyList<RegraDerivacao>>(StringComparer.Ordinal)
        {
            [OpcaoPelasCotasDaLei.Dado] = OpcaoPelasCotasDaLei.RegrasDaOpcao,
            [OrigemEscolar.DadoEgresso] = [RegraDerivacao.CriarBooleana(Quando("CERTIFICADO", true))],
        });
    }
}
