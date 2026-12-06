namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Mocks, processo e dados de teste partilhados pelos testes do handler que define os documentos exigidos.
/// </summary>
internal static class ApoioDosDocumentosExigidos
{
    /// <summary>O código do formulário que as exigências dos testes citam: o cenário o declara na fase da exigência.</summary>
    internal const string CodigoDoFormularioDaExigencia = "FORMULARIO_DA_EXIGENCIA";

    /// <summary>A exigência geral e obrigatória na fase, citando o formulário de teste: o código do formulário é obrigatório em toda exigência.</summary>
    internal static ItemDocumentoExigidoDeTeste GeralNoFormularioDaExigencia(Guid faseId, Guid tipoDocumentoId) =>
        ItemDocumentoExigidoDeTeste.Geral(faseId, tipoDocumentoId).NoFormulario(CodigoDoFormularioDaExigencia);

    /// <summary>FormatosPermitidos é obrigatório — QUALQUER é o valor neutro dos testes que não são sobre formato.</summary>
    internal static readonly JsonElement Qualquer = JsonSerializer.SerializeToElement("QUALQUER");

    internal sealed record Mocks(
        IProcessoSeletivoRepository Repository,
        ITipoDocumentoReader TipoDocumentoReader,
        IDadoCandidatoReader DadoCandidatoReader,
        IModeloDeDocumentoRepository Modelos,
        IUnitOfWork UnitOfWork);

    internal static Mocks NovosMocks(ProcessoSeletivo? processo, Guid processoId)
    {
        IProcessoSeletivoRepository repository = Substitute.For<IProcessoSeletivoRepository>();
        repository.ObterParaMutacaoAsync(processoId, Arg.Any<CancellationToken>()).Returns(processo);

        return new Mocks(
            repository,
            Substitute.For<ITipoDocumentoReader>(),
            Substitute.For<IDadoCandidatoReader>(),
            Substitute.For<IModeloDeDocumentoRepository>(),
            Substitute.For<IUnitOfWork>());
    }

    /// <summary>O processo passa a ter o formulário que as exigências dos testes citam, facultativo e na fase dada.</summary>
    internal static void DeclararOFormularioDaExigencia(ProcessoSeletivo processo, Guid faseId)
    {
        FormularioDeclarado formulario = new(CodigoDoFormulario.Criar(CodigoDoFormularioDaExigencia).Value!, faseId, Obrigatorio: false);
        processo.DefinirFormulario(formulario, null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao), itensDaCriacao: null, new(null, null), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio, Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta.PosicoesEnviadas.DasPaginasEnviadas([.. (FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao)).Select(static pagina => pagina.Codigo)])).IsSuccess.Should().BeTrue();
    }

    internal static Task<Result> HandleAsync(Mocks mocks, DefinirDocumentosExigidosCommand command) =>
        DefinirDocumentosExigidosCommandHandler.Handle(
            command,
            mocks.Repository,
            new CadastrosDosDocumentosExigidos(mocks.TipoDocumentoReader, mocks.DadoCandidatoReader, mocks.Modelos, Substitute.For<Unifesspa.UniPlus.Configuracao.Contracts.IModalidadeReader>()),
            mocks.UnitOfWork,
            CancellationToken.None);

    internal static TipoDocumentoView TipoDocumentoResultado(Guid id) =>
        new(id, "IDENTIDADE", "Documento de identidade", "PESSOAL", ClassificacaoDeProtecao.Pessoal, "Comprovação documental do candidato.", "CUMPRIMENTO_OBRIGACAO_LEGAL", ProtecaoAprovada: true);

    internal static FaseCronograma FaseQualquer() => FaseCronograma.Criar(Unifesspa.UniPlus.Selecao.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            Guid.CreateVersion7(), "INSCRICAO", OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: true,
            coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(1, Inicio: null, Fim: null, UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [], RegraRecurso: null),
        bancasRequeridas: []).Value!;

    // Os valores são os tipos do cadastro de tipos de deficiência, que o catálogo entrega como valores do dado.
    internal static DadoCandidatoView DadoTipoDeficiencia() => new(
        Guid.CreateVersion7(), "TIPO_DEFICIENCIA", "Tipo de deficiência", "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Declarado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico),
        ["DEFICIENCIA_VISUAL", "TEA"], "INSCRICAO", "CAMPO_FORMULARIO:TIPO_DEFICIENCIA",
        [new DadoValorDominioViewItem("DEFICIENCIA_VISUAL", "Deficiência visual", 0, Ativo: true),
         new DadoValorDominioViewItem("TEA", "Transtorno do espectro autista", 1, Ativo: true)],
        CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.TiposDeDeficiencia), Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("SENSIVEL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
    { Dependencias = [] };

    /// <summary>
    /// Faz o processo coletar o dado, que é o que torna um gatilho sobre ele resolvível.
    ///
    /// Sem isto, a exigência condicionada nunca se aplicaria a candidato nenhum — o dado
    /// ficaria indeterminado para sempre, e a exigência pendente. O comando recusa por isso.
    /// </summary>
    internal static void ColetarDado(ProcessoSeletivo processo, string codigo, TipoDeCampo tipoDeCampo = TipoDeCampo.EscolhaUnica)
    {
        DadoColetado dado = DadoColetadoDeTeste.Coletando(codigo, 0).DoTipo(tipoDeCampo).ComObrigatoriedade(Obrigatoriedade.Sempre).Construir();
        processo.DefinirItens([dado]).IsSuccess.Should().BeTrue();
    }

    /// <summary>Processo com o grupo da composição familiar no formulário, e o catálogo com o campo de membro.</summary>
    internal static (ProcessoSeletivo Processo, FaseCronograma Fase, Mocks Mocks, Guid TipoDocumentoId) ProcessoComComposicaoFamiliar()
    {
        CenarioDaExigencia cenario = ProcessoComUmaFase([DeclaracaoIrpfDoMembro(), MaioridadeDoMembro()]);
        cenario.Processo.DefinirItens([], grupos: [GrupoDaComposicaoFamiliar()]).IsSuccess.Should().BeTrue();

        return (cenario.Processo, cenario.Fase, cenario.Mocks, cenario.TipoDocumentoId);
    }

    private static GrupoColetado GrupoDaComposicaoFamiliar() =>
        GrupoColetadoDeTeste.Agrupando("COMPOSICAO_FAMILIAR", 0)
            .ComOcorrencias(1, 10)
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .ComCampos(DadoColetadoDeTeste.Coletando(IdadeDoMembro.Nascimento, 0).DoTipo(TipoDeCampo.Data).Construir(),
                DadoColetadoDeTeste.Coletando("DECLARA_IRPF_MEMBRO_FAMILIA", 1).ComRotulo("Declara imposto de renda").ComObrigatoriedade(Obrigatoriedade.Sempre).Construir())
            .Construir();

    private static DadoCandidatoView MaioridadeDoMembro() => DeclaracaoIrpfDoMembro() with
    {
        Codigo = IdadeDoMembro.Maioridade,
        Nome = "Maioridade do membro",
        Binding = "ATRIBUTO_CANDIDATO:MAIOR_IDADE_MEMBRO_FAMILIA",
        Origem = CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado),
    };

    private static DadoCandidatoView DeclaracaoIrpfDoMembro() =>
        new(Guid.CreateVersion7(), "DECLARA_IRPF_MEMBRO_FAMILIA", "Declara imposto de renda", "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.SimOuNao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Declarado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico),
            null, "INSCRICAO", "CAMPO_FORMULARIO:DECLARA_IRPF_MEMBRO_FAMILIA", null, null, Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, Escopo: CodigoComRotulo<EscopoDado>.De(CatalogoDe<EscopoDado>.Obter("MEMBRO_GRUPO")), ProtecaoAprovada: true)
        { Dependencias = [] };

    /// <summary>O formulário da exigência fica na última fase do cronograma, que é a fase das exigências desses testes.</summary>
    internal static (ProcessoSeletivo Processo, Mocks Mocks, Guid TipoDocumentoId) ProcessoComAmplaConcorrencia(params FaseCronograma[] fases)
    {
        ProcessoSeletivo processo = NovoProcesso("PS Convocação");
        processo.DefinirDistribuicaoVagas([ProcessoSeletivoConformeBuilder.DistribuicaoAmplaConcorrencia()], DadosDeModalidadeDeTeste.DoCatalogo)
            .IsSuccess.Should().BeTrue();
        processo.DefinirCronogramaFases(fases, []).IsSuccess.Should().BeTrue();
        DeclararOFormularioDaExigencia(processo, processo.CronogramaFases.OrderBy(static f => f.Ordem).Last().Id);

        Mocks mocks = NovosMocks(processo, processo.Id);
        Guid tipoDocumentoId = Guid.CreateVersion7();
        ConfigurarTipoDeDocumento(mocks, tipoDocumentoId);
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>())
            .Returns(CatalogoDoConjuntoBasico.Com(CadastrosVivos.DadosDeModalidade()));
        return (processo, mocks, tipoDocumentoId);
    }

    /// <summary>O processo, uma fase, os mocks do handler e o id do tipo de documento que o leitor devolve.</summary>
    internal sealed record CenarioDaExigencia(ProcessoSeletivo Processo, FaseCronograma Fase, Mocks Mocks, Guid TipoDocumentoId)
    {
        /// <summary>Exigência geral e obrigatória, sem condições nem bases legais, com qualquer formato.</summary>
        internal ItemDocumentoExigidoDeTeste ItemGeral(JsonElement? formatosPermitidos = null, int? tamanhoMaximoBytes = null)
        {
            ItemDocumentoExigidoDeTeste item = GeralNoFormularioDaExigencia(Fase.Id, TipoDocumentoId).ComTamanhoMaximo(tamanhoMaximoBytes);
            return formatosPermitidos is { } formatos ? item.ComFormatos(formatos) : item;
        }

        internal ItemDocumentoExigidoDeTeste ItemCondicional(CondicaoGatilhoInput condicao) => ItemGeral().Condicional(condicao);

        /// <summary>O leitor de tipos passa a devolver o tipo dado para o id do cenário (ou nenhum, quando é <see langword="null"/>).</summary>
        internal CenarioDaExigencia ComTipoDeDocumento(Func<Guid, TipoDocumentoView?> tipo)
        {
            Mocks.TipoDocumentoReader.ObterPorIdAsync(TipoDocumentoId, Arg.Any<CancellationToken>()).Returns(tipo(TipoDocumentoId));
            return this;
        }

        internal DefinirDocumentosExigidosCommand Comando(ItemDocumentoExigidoInput item) =>
            new(Processo.Id, [RegraDeComprovacaoDeTeste.DeDocumento(item).Construir()]);

        internal DefinirDocumentosExigidosCommand Comando(ItemDocumentoExigidoDeTeste item) => Comando(item.Construir());

        internal Task<Result> DefinirAsync(ItemDocumentoExigidoDeTeste item) => HandleAsync(Mocks, Comando(item));
    }

    internal static ProcessoSeletivo NovoProcesso(string nome) =>
        ProcessoSeletivo.Criar(
            nome, TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.ImportacaoExterna, Guid.NewGuid(),
            UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadoresDeTeste.Novo());

    /// <summary>
    /// Os leitores ficam sem configuração: serve aos testes que provam a recusa antes de qualquer leitura.
    /// </summary>
    internal static CenarioDaExigencia ProcessoComUmaFaseSemLeitoresConfigurados()
    {
        ProcessoSeletivo processo = NovoProcesso("PS Handler");
        FaseCronograma fase = FaseQualquer();
        processo.DefinirCronogramaFases([fase], []).IsSuccess.Should().BeTrue();
        DeclararOFormularioDaExigencia(processo, fase.Id);

        return new CenarioDaExigencia(processo, fase, NovosMocks(processo, processo.Id), Guid.CreateVersion7());
    }

    /// <summary>O leitor de tipos devolve o tipo de documento; o de dados, o catálogo, quando ele é informado.</summary>
    internal static CenarioDaExigencia ProcessoComUmaFase(IReadOnlyList<DadoCandidatoView>? catalogoDeDados = null)
    {
        CenarioDaExigencia cenario = ProcessoComUmaFaseSemLeitoresConfigurados();
        ConfigurarTipoDeDocumento(cenario.Mocks, cenario.TipoDocumentoId);
        if (catalogoDeDados is not null)
        {
            cenario.Mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com(catalogoDeDados).Select(static dado => dado.PontoResolucao == "RESULTADO_FINAL" ? dado with { PontoResolucao = "INSCRICAO" } : dado).ToList());
        }

        return cenario;
    }

    private static void ConfigurarTipoDeDocumento(Mocks mocks, Guid tipoDocumentoId) =>
        mocks.TipoDocumentoReader.ObterPorIdAsync(tipoDocumentoId, Arg.Any<CancellationToken>())
            .Returns(TipoDocumentoResultado(tipoDocumentoId));
}
