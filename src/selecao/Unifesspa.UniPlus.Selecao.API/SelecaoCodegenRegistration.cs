namespace Unifesspa.UniPlus.Selecao.API;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.ExternalServices;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Wolverine;

/// <summary>
/// Opt-ins de codegen Wolverine do módulo Seleção (ADR-0098): portas cujo concreto é interno ou nasce de
/// fábrica, e serviços cuja instância é compartilhada no escopo. O código gerado resolve-os do contêiner sob
/// <c>ServiceLocationPolicy.NotAllowed</c>. A unidade de trabalho é declarada uma vez, em
/// <c>MonolitoCodegenRegistration</c>. Composto pelo host no <c>configureRouting</c> de
/// <c>UseWolverineOutboxCascading</c>, para que <c>WolverineOutboxConfiguration</c> permaneça agnóstico
/// dos tipos de cada módulo.
/// </summary>
public static class SelecaoCodegenRegistration
{
    /// <summary>
    /// Aplica os opt-ins de codegen do Seleção ao <paramref name="opts"/>.
    /// </summary>
    public static void ConfigurarCodegenWolverine(WolverineOptions opts)
    {
        ArgumentNullException.ThrowIfNull(opts);

        OptInDasLeituras(opts);
        OptInDasPortasDePublicacoes(opts);
        OptInDasPortasInternasDaSelecao(opts);
        OptInDasDecisoesDaHomologacao(opts);
        OptInDoQueSegueOCalculoDaClassificacao(opts);
        OptInDasPortasDoRecurso(opts);
        OptInDasPortasRegistradasPorFabrica(opts);
        OptInDasBancas(opts);
        OptInDasPortasDeUnidadeConcessaoERespostas(opts);
        OptInDosEnviosEDaManifestacao(opts);
    }

    private static void OptInDosEnviosEDaManifestacao(WolverineOptions opts)
    {
        OptInDasPortasDoEnvioDoFormulario(opts);
        OptInDaLimpezaEDaConfirmacaoDoEmail(opts);
    }

    // A limpeza dos arquivos pendentes e a confirmação do endereço da entrevista.
    private static void OptInDaLimpezaEDaConfirmacaoDoEmail(WolverineOptions opts)
    {
        OptInDaAgendaDeLimpezaDeArquivos(opts);
        OptInDaConfirmacaoDoEmailDaBanca(opts);
        OptInDaManifestacaoDeInteresse(opts);
    }

    private static void OptInDoQueSegueOCalculoDaClassificacao(WolverineOptions opts)
    {
        OptInDosPareceresDaClassificacao(opts);
        OptInDosApontamentosDaClassificacao(opts);
        OptInDoDocumentoDoResultado(opts);
    }

    private static void OptInDasLeituras(WolverineOptions opts)
    {
        OptInDasLeiturasDeAtendimentoEDeOferta(opts);
        OptInDasLeiturasDoCronograma(opts);
        OptInDasLeiturasDeClassificacaoEDoTipoDeProcesso(opts);
        OptInDasLeiturasDosCadastrosDaInscricao(opts);
    }

    // O que o envio de um formulário grava junto: a correção que estava pendente, o vínculo dos documentos e o histórico deles.
    private static void OptInDasPortasDoEnvioDoFormulario(WolverineOptions opts)
    {
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IAplicacaoDaCorrecaoNoEnvio>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IVinculoDosDocumentosNoEnvio>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IHistoricoDosDocumentosNoEnvio>();
    }

    // Os concretos são internal à Infrastructure do Seleção, e o codegen roda em Selecao.API.
    private static void OptInDaManifestacaoDeInteresse(WolverineOptions opts)
    {
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IPrazosDaManifestacaoDeInteresseRepository>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IManifestacoesDeInteresseRepository>();
    }

    private static void OptInDasPortasDeUnidadeConcessaoERespostas(WolverineOptions opts)
    {
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IUnidadeReader>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IConcessoesAtivasDoSujeito>();
        // A leitura e a gravação compartilham a memória do escopo com as demais dependências.
        opts.CodeGeneration.AlwaysUseServiceLocationFor<RespostasCifradasLidas>();
    }

    private static void OptInDaAgendaDeLimpezaDeArquivos(WolverineOptions opts) =>
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IArquivosAApagarRepository>();

    private static void OptInDaConfirmacaoDoEmailDaBanca(WolverineOptions opts)
    {
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IConfirmacaoDoEmailDaBancaRepository>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IResumoDoCodigoDoEmail>();
    }

    // O pedido, a geração e a consulta do documento: os repositórios e o gerador de planilha são internos, e o gerador de PDF e o
    // armazenamento nascem de fábrica.
    private static void OptInDoDocumentoDoResultado(WolverineOptions opts)
    {
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IDocumentosDoResultadoRepository>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IGravacaoEmTransacaoCurta>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<INomesDasInscricoes>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IGeradorDePdf>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IGeradorDePlanilha>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Unifesspa.UniPlus.Application.Abstractions.Storage.IArmazenamentoDosArquivosVerificados>();
    }

    private static void OptInDasBancas(WolverineOptions opts)
    {
        OptInDaComposicaoDasBancas(opts);
        OptInDosCadastrosDasBancas(opts);
        OptInDaAgendaDasBancas(opts);
    }

    // Os concretos compartilham o contexto do banco do escopo.
    private static void OptInDaComposicaoDasBancas(WolverineOptions opts)
    {
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IComposicaoDaBancaRepository>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IFormaDeEncaminhamentoRepository>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<ICadastroDaBancaRepository>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IParametrosDaEntrevistaRepository>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IAtuacoesDaPessoaNasBancas>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IMinhasDesignacoes>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IAtosPraticadosPelasBancas>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IUnidadeDaFaseNaVersaoVigente>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IUnidadeDasBancasNaVersaoVigente>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IAcessoNaFaseDoProcesso>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IVerificadorDeAcesso>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IRegistroDaConsultaDeConta>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<ILimiteDeConsultasDeConta>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IContasPorCpf>();
    }

    private static void OptInDosCadastrosDasBancas(WolverineOptions opts)
    {
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IAvaliacoesDaConvocacaoRepository>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IEncaminhamentosDaConvocacaoRepository>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IRascunhosDaConferenciaRepository>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IDesignacoesDeQuemAvaliaRepository>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IResultadosDasAvaliacoesRepository>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IJulgamentosDoDefinitivoRepository>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<ICifradorDoParecer>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<INumerosDasInscricoes>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IIdentificacaoDasInscricoes>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IVotacoesDaAvaliacaoRepository>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<AvisoDePreAnaliseSemConclusao>();
        OptInDaListaDeConferenciaDaAnalise(opts);
    }

    // A escolha da lista é lida pela consulta das análises e pelos cadastros abertos pela banca.
    private static void OptInDaListaDeConferenciaDaAnalise(WolverineOptions opts)
    {
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IEscolhaDaListaDeConferenciaRepository>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Unifesspa.UniPlus.Configuracao.Contracts.IListaDeConferenciaReader>();
    }

    private static void OptInDaAgendaDasBancas(WolverineOptions opts)
    {
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IAgendaDasBancasRepository>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<ISessoesDasConvocacoes>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IAgendaDasBancasReader>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<ITrabalhoDasBancasReader>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<ICifradorDeLinkDaSala>();
        // O concreto e o que ele usa são internos.
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas.Salas.IAtualizacaoDasSalas>();
        // O concreto é público, mas os testes o trocam, e ele não pode ser de instância única porque usa o contexto do banco do escopo.
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IConvocacaoReader>();
    }

    // Leituras de catálogos da Configuração consumidas pelos handlers do processo (ADR-0056): o contrato é
    // público, mas o concreto é internal à Configuracao.Infrastructure, e o codegen não emite `new` de tipo
    // não público de outro assembly. Atendimento especializado, vagas e modalidades.
    private static void OptInDasLeiturasDeAtendimentoEDeOferta(WolverineOptions opts)
    {
        opts.CodeGeneration.AlwaysUseServiceLocationFor<ICondicaoAtendimentoReader>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IRecursoAcessibilidadeReader>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<ITipoDeficienciaReader>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IOfertaCursoReader>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IModalidadeReader>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IReferenciaReservaDemograficaReader>();
    }

    // Mesmo motivo das leituras de atendimento e oferta. Cronograma de fases: tipo de fase, tipo de banca,
    // precedências entre fases, calendário de dias úteis vigente e tipos de etapa, congelados por snapshot-copy.
    private static void OptInDasLeiturasDoCronograma(WolverineOptions opts)
    {
        opts.CodeGeneration.AlwaysUseServiceLocationFor<ITipoFaseReader>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<ITipoBancaReader>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IPrecedenciaFaseReader>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IAssinanteReader>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<ICalendarioVigenteReader>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<ITipoEtapaReader>();
    }

    // Mesmo motivo das leituras de atendimento e oferta. Tipo de processo, pesos por área do ENEM, base legal do
    // FADA e vocabulário de dados do candidato (validação do predicado de desempate).
    private static void OptInDasLeiturasDeClassificacaoEDoTipoDeProcesso(WolverineOptions opts)
    {
        opts.CodeGeneration.AlwaysUseServiceLocationFor<ITipoProcessoReader>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IPesoAreaEnemReader>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IBaseLegalDoFadaReader>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IDadoCandidatoReader>();
    }

    // Mesmo motivo das leituras de atendimento e oferta. Cadastros que a inscrição congela: tipos e categorias
    // de documento, termos de consentimento e modelos de formulário.
    private static void OptInDasLeiturasDosCadastrosDaInscricao(WolverineOptions opts)
    {
        opts.CodeGeneration.AlwaysUseServiceLocationFor<ITipoDocumentoReader>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IModeloDeDocumentoAtivoReader>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<ICategoriaDocumentoReader>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<ITermoConsentimentoReader>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IModeloFormularioReader>();
    }

    // Portas de Publicações (ADR-0056, ADR-0170): o catálogo de tipos de ato confere o tipo declarado antes de
    // publicar, e o registro de atos é escrito na transação do domínio que publica. Os concretos são internal ao
    // módulo de Publicações.
    private static void OptInDasPortasDePublicacoes(WolverineOptions opts)
    {
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Unifesspa.UniPlus.Publicacoes.Contracts.ITipoAtoPublicadoReader>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Unifesspa.UniPlus.Publicacoes.Contracts.IRegistroDeAtoNormativo>();
    }

    // Portas cujo concreto é internal à Infrastructure do Seleção, e o codegen roda em Selecao.API. Leitores de
    // inscrição, índice cego e lotes do ENEM e do INEP também dependem de serviços de criptografia que o codegen
    // não monta em tempo de compilação.
    private static void OptInDasDecisoesDaHomologacao(WolverineOptions opts)
    {
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao.IDecisaoDaHomologacaoDasInscricoes>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IDecisoesDaHomologacaoRepository>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IDecisoesDoConflitoDoInepRepository>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IPublicacoesDoCalculoRepository>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IResultadoDaPessoaNaClassificacao>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<ICifradorDeTextoSensivel>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IGravacaoDosDadosCalculados>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<ILeitorDasRespostasDasInscricoes>();
    }

    // O serviço que confere e grava os pareceres e o repositório deles são internos, e o código gerado do handler não consegue construí-los.
    private static void OptInDosPareceresDaClassificacao(WolverineOptions opts)
    {
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Unifesspa.UniPlus.Selecao.Application.Services.PareceresDaClassificacao.IEmissaoDosPareceresDaClassificacao>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres.IConsultaDosPareceresDaClassificacao>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres.IReleituraDoParecer>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IPareceresDaClassificacaoRepository>();
    }

    // O serviço que registra os apontamentos de erro e o repositório deles são internos.
    private static void OptInDosApontamentosDaClassificacao(WolverineOptions opts)
    {
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Unifesspa.UniPlus.Selecao.Application.Services.ApontamentosDaClassificacao.IRegistroDoApontamentoDeErro>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Unifesspa.UniPlus.Selecao.Application.Abstractions.IApontamentosDeErroRepository>();
    }

    private static void OptInDasPortasDoRecurso(WolverineOptions opts)
    {
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IPrazoDeRecursoRepository>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IRecursosApresentados>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IReexamesDosRecursos>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IDocumentosDoRecurso>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IItensDoParecerPublicado>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<ITravaDaInscricao>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IJulgamentosDeRecurso>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<EncaminhamentoPelaUnidade>();
    }

    private static void OptInDasPortasInternasDaSelecao(WolverineOptions opts)
    {
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IRegraCatalogoReader>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IFasesIniciadasDoProcesso>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<ICertameDivulgadoRepository>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IEncerramentoDoPrazoRepository>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<LeituraIsoladaDosPrazos>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IHistoricoDaInscricaoRepository>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IResolvedorDaUnidadeResponsavel>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IConferenciaEnderecoGeo>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IInscritosDaEdicaoDoEnem>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<ILeitorDasEdicoesDoEnem>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IGeracaoDeEnvioAoInepRepository>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IRecebimentoDeParteDoEnvioRepository>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<ILoteDeNotasDoEnemRepository>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IIndiceCegoDoCpf>();
    }

    // Portas registradas por fábrica, opacas ao codegen (ADR-0098): o acervo público adia a resolução do storage
    // até o uso, o armazenamento do candidato deriva credencial própria das opções, a porta de impedimento
    // nasce de uma implementação do host que o módulo dono substitui, e a consulta do vínculo ativo depende de haver
    // endereço do sistema acadêmico na configuração.
    private static void OptInDasPortasRegistradasPorFabrica(WolverineOptions opts)
    {
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IAcervoPublico>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<ArmazenamentoDoCandidato>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IInscricaoDoSujeitoNoProcesso>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IConsultaDoVinculoAtivo>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IChamadasPublicadasReader>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IConsultasDeVinculoRepository>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<ICpfsDasInscricoes>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IProcessoSeletivoRepository>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IRegistroCodecsEnvelope>();
    }
}
