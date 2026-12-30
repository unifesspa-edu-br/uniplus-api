namespace Unifesspa.UniPlus.Selecao.Application.Registro;

using Commands.CalculosDaClassificacao;

using Microsoft.Extensions.DependencyInjection;

using Services;
using Services.AcessoPelaBanca;
using Services.ApontamentosDaClassificacao;
using Services.ClassificacaoPelaBanca;
using Services.Comprovantes;
using Services.ConsultaDosPareceres;
using Services.DecisaoDaHomologacao;
using Services.GradeDeInscricoes;
using Services.InscricaoAdministrativa;
using Services.Inscricoes;
using Services.ListagemDeInscricoes;
using Services.ParecerDaBanca;
using Services.PareceresDaClassificacao;
using Services.Recursos;
using Services.Recursos.Reexame;
using Services.Resultados;

public static class RegistroDasInscricoesNaApplication
{
    public static IServiceCollection AddInscricoesDaSelecao(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        AddDecisoesDaHomologacao(services);
        AddClassificacaoPelaBanca(services);
        AddTitularPeriodoEVersaoDaInscricao(services);
        AddInicioDescarteECancelamentoDaInscricao(services);
        AddEnvioDaInscricao(services);
        AddConsultaDaInscricaoPeloCandidato(services);
        AddDocumentosDaInscricao(services);
        AddComprovanteDaInscricao(services);
        AddRascunhosDaInscricao(services);
        AddConsultaAdministrativaDasInscricoes(services);
        AddResultadosERecursosDaPessoaCandidata(services);
        AddAtosDaBancaDeRecurso(services);
        return services.AddConvocacoesDaInscricao();
    }

    private static void AddDecisoesDaHomologacao(IServiceCollection services)
    {
        services.AddScoped<ConferenciaDaVersaoDoAto>();
        services.AddScoped<ConferenciaDoMotivoDoParecer>();
        services.AddScoped<ConferenciaDasCondicoesDoAto>();
        services.AddScoped<IDecisaoDaHomologacaoDasInscricoes, DecisaoDaHomologacaoDasInscricoes>();
        services.AddScoped<GravacaoDasDecisoes>();
    }

    private static void AddClassificacaoPelaBanca(IServiceCollection services)
    {
        services.AddScoped<ResolvedorDoAtoDaBancaDaClassificacao>();
        services.AddScoped<BancasEmQueAPessoaEmiteParecer>();
        services.AddScoped<ConferenciaDoCalculoDaBanca>();
        AddPareceresDaClassificacao(services);
        AddApontamentosDaClassificacao(services);
    }

    private static void AddPareceresDaClassificacao(IServiceCollection services)
    {
        services.AddScoped<ConferenciaDoCalculoDoParecer>();
        services.AddScoped<ComparacaoDoParecerDaClassificacao>();
        services.AddScoped<ConferenciaDasPessoasDoParecer>();
        services.AddScoped<ConferenciaDoParecer>();
        services.AddScoped<GravacaoDosPareceres>();
        services.AddScoped<IEmissaoDosPareceresDaClassificacao, EmissaoDosPareceresDaClassificacao>();
        AddConsultaDosPareceres(services);
    }

    private static void AddConsultaDosPareceres(IServiceCollection services)
    {
        services.AddScoped<AberturaDaConsulta>();
        services.AddScoped<PareceresDasInscricoesNoCalculo>();
        services.AddScoped<InscricoesDaBancaNoCalculo>();
        services.AddScoped<DetalheDasInscricoesDaBanca>();
        services.AddScoped<SituacaoDosPareceresDoCalculo>();
        services.AddScoped<SituacaoDosResultadosDaBanca>();
        services.AddScoped<IReleituraDoParecer, ReleituraDoParecer>();
        services.AddScoped<ProjetorDosPareceres>();
        services.AddScoped<IConsultaDosPareceresDaClassificacao, ConsultaDosPareceresDaClassificacao>();
    }

    private static void AddApontamentosDaClassificacao(IServiceCollection services)
    {
        services.AddScoped<ConferenciaDoApontamento>();
        services.AddScoped<GravacaoDoApontamento>();
        services.AddScoped<IRegistroDoApontamentoDeErro, RegistroDoApontamentoDeErro>();
    }

    private static void AddTitularPeriodoEVersaoDaInscricao(IServiceCollection services)
    {
        services.AddScoped<InscricaoDoDono>();
        services.AddScoped<PeriodoDaInscricaoResolver>();
        services.AddScoped<PrazoDoFormularioResolver>();
        services.AddScoped<PermissaoParaAlterarArquivosResolver>();
        services.AddScoped<PrazosAEncerrarDoProcesso>();
        services.AddScoped<LeituraIsoladaDosPrazos>();
        services.AddScoped<FimDoPrazoDoPreenchimento>();
        services.AddScoped<VersaoDaInscricaoResolver>();
        services.AddScoped<ContextoDaVersaoFixadaResolver>();
    }

    private static void AddInicioDescarteECancelamentoDaInscricao(IServiceCollection services)
    {
        services.AddScoped<InicioDaInscricao>();
        services.AddScoped<DescarteDaInscricao>();
        services.AddScoped<DescarteDaCorrecaoPendente>();
        services.AddScoped<CancelamentoDaInscricaoPeloTitular>();
    }

    private static void AddEnvioDaInscricao(IServiceCollection services)
    {
        services.AddScoped<ConferenciaDoEnderecoDaInscricao>();
        services.AddScoped<ConferenciaDosMunicipiosDaInscricao>();
        services.AddScoped<ConferenciaDasRespostasDoEnvio>();
        services.AddScoped<PreparacaoDoEnvioDaInscricao>();
        services.AddScoped<ConferenciaDoEnvioDaInscricao>();
        services.AddScoped<RegistroDoEnvioDaInscricao>();
        services.AddScoped<ApuracaoDaConclusaoNoEnvio>();
        services.AddScoped<AvaliacaoDaConclusaoDaFase>();
        services.AddScoped<SubmissaoDaInscricao>();
    }

    private static void AddConsultaDaInscricaoPeloCandidato(IServiceCollection services)
    {
        services.AddScoped<VisaoDaInscricaoDoCandidato>();
        services.AddScoped<LeituraDaInscricao>();
        services.AddScoped<RelogioDoEnvio>();
        services.AddScoped<ConsultaDaAvaliacaoDaInscricao>();
        services.AddScoped<PreparacaoDaAvaliacaoDaInscricao>();
        services.AddScoped<ProcessosDasInscricoes>();
    }

    private static void AddDocumentosDaInscricao(IServiceCollection services)
    {
        services.AddScoped<DocumentosEnviadosDaInscricao>();
        services.AddScoped<AcessoAoDocumentoDaInscricao>();
        services.AddScoped<InicioDoEnvioDeDocumento>();
        services.AddScoped<DocumentoDoArquivoNovo>();
        services.AddScoped<ArquivoDoPedidoDeEnvio>();
        services.AddScoped<ConfirmacaoDoEnvioDeDocumento>();
        services.AddScoped<RemocaoDoArquivoDaInscricao>();
    }

    private static void AddComprovanteDaInscricao(IServiceCollection services)
    {
        services.AddScoped<PrazoDaCorrecaoDaInscricao>();
        services.AddScoped<CancelamentoDoComprovante>();
        services.AddScoped<MontadorDoComprovante>();
    }

    // A consulta administrativa, com a revelação de um campo e a abertura de um documento. As portas entram por construtor de
    // cada serviço, e cada handler os recebe prontos, sem service location.
    private static void AddConsultaAdministrativaDasInscricoes(IServiceCollection services)
    {
        services.AddScoped<AcessoARevelacaoDoCampo>();
        services.AddScoped<LeituraDoIdentificador>();
        services.AddScoped<ClassificacaoDaExigenciaDoArquivo>();
        services.AddScoped<DecisaoDoAcessoAoDocumento>();
        services.AddScoped<EmissaoDoAcessoAoArquivo>();
        services.AddScoped<LeituraDaGradeDoProcesso>();
        services.AddScoped<ProjetorDaInscricaoAdministrativa>();
        services.AddScoped<LeituraDaInscricaoAdministrativa>();
        services.AddScoped<LeituraDosRegistrosDaInscricao>();
        services.AddScoped<ProjetorDaListagemDeInscricoes>();
    }

    // Salvar e descrever o rascunho: as portas entram por construtor de cada serviço, e o handler e a consulta dos
    // indicadores os recebem prontos, sem service location.
    private static void AddRascunhosDaInscricao(IServiceCollection services)
    {
        services.AddScoped<InscricaoAtivaDoCandidato>();
        services.AddScoped<RascunhoDoCandidato>();
        services.AddScoped<ConferenciaDoPedidoDoRascunho>();
        services.AddScoped<SalvamentoDoRascunho>();
        services.AddScoped<RespostaDoRascunho>();
        services.AddScoped<DescricaoDosRascunhos>();
    }

    private static void AddResultadosERecursosDaPessoaCandidata(IServiceCollection services)
    {
        services.AddScoped<LeituraDasPublicacoesDaClassificacao>();
        services.AddScoped<MontagemDosDetalhesDoResultado>();
        services.AddScoped<HabilitacaoDaInscricao>();
        services.AddScoped<ListaDosResultadosDaInscricao>();
        services.AddScoped<LeituraDosResultadosRecorriveis>();
        AddRecursoDaPessoaCandidata(services);
        AddAberturaEEncaminhamentoDoJulgamento(services);
    }

    private static void AddRecursoDaPessoaCandidata(IServiceCollection services)
    {
        services.AddScoped<ListaDosRecursosDaInscricao>();
        services.AddScoped<ConsultaDoRecursoApresentado>();
        services.AddScoped<FormularioParaRecorrer>();
        AddConferenciaDosDocumentosDoRecurso(services);
        AddRecebimentoDoRecurso(services);
        AddReexameDoRecurso(services);
        AddDocumentosDoRecurso(services);
    }

    private static void AddRecebimentoDoRecurso(IServiceCollection services)
    {
        services.AddScoped<ConferenciaDoRecurso>();
        services.AddScoped<RegistroDosDocumentosReenviados>();
        services.AddScoped<RecebimentoDoRecurso>();
        services.AddScoped<MontagemDoComprovanteDoRecurso>();
    }

    private static void AddReexameDoRecurso(IServiceCollection services)
    {
        services.AddScoped<LeituraDoReexame>();
        services.AddScoped<PreparoDoReexame>();
        services.AddScoped<ConferenciaDoEstadoParaOReexame>();
        services.AddScoped<ConclusaoDoReexame>();
        services.AddScoped<AberturaDoArquivoDoReexame>();
        services.AddScoped<ItensDoReexameAberto>();
        services.AddScoped<AberturaDoReexame>();
        services.AddScoped<ListagemDosReexames>();
    }

    private static void AddAberturaEEncaminhamentoDoJulgamento(IServiceCollection services)
    {
        services.AddScoped<AberturaDoJulgamento>();
        services.AddScoped<BancasDoRecursoDaChamada>();
        services.AddScoped<DistribuicaoDoRecursoDeChamada>();
        services.AddScoped<SituacaoDosRecursosSemBanca>();
        services.AddScoped<ConsultaDosRecursosSemBanca>();
        services.AddScoped<AcessoDosRecursosExibidos>();
        services.AddScoped<DadosDosRecursosExibidos>();
        services.AddScoped<AptidaoDasBancasDoRecurso>();
        services.AddScoped<DestinoForaDeChamada>();
        services.AddScoped<EncaminhamentoDosRecursos>();
        services.AddScoped<BancasDoRecursoSobTrava>();
        services.AddScoped<EncaminhamentoPelaUnidade>();
    }

    private static void AddConferenciaDosDocumentosDoRecurso(IServiceCollection services)
    {
        services.AddScoped<DocumentosAReenviarDaPessoa>();
        services.AddScoped<DocumentosNaoAceitosNoFormulario>();
        services.AddScoped<IntegrantesDaFamiliaNaChamada>();
        services.AddScoped<ConferenciaDosDocumentosNaoAceitos>();
    }

    private static void AddDocumentosDoRecurso(IServiceCollection services)
    {
        services.AddScoped<LeituraDoArquivoDoRecurso>();
        services.AddScoped<InicioDoEnvioNoRecurso>();
        services.AddScoped<ConfirmacaoDoEnvioNoRecurso>();
        services.AddScoped<RetiradaDoArquivoDoRecurso>();
    }

    private static void AddAtosDaBancaDeRecurso(IServiceCollection services)
    {
        services.AddScoped<ResolvedorDoAtoDaBancaDeRecurso>();
        services.AddScoped<QuemAvaliouAPessoa>();
        services.AddScoped<InicioDosJulgamentos>();
        services.AddScoped<MontagemDaAtuacaoNoJulgamento>();
        services.AddScoped<MotivosDoJulgamento>();
        services.AddScoped<DecisoesPublicadasDoRecurso>();
        services.AddScoped<AcessoAoJulgamentoDaBanca>();
        services.AddScoped<AcessoAoEncaminhamentoDoRecurso>();
        services.AddScoped<AcessoAosRecursosSemBanca>();
        services.AddScoped<DadosProtegidosDoJulgamento>();
        services.AddScoped<JulgamentoSobTrava>();
        services.AddScoped<GravacaoDoJulgamento>();
        AddNotasDoRecurso(services);
        AddConteudoDoRecursoDaBanca(services);
    }

    private static void AddNotasDoRecurso(IServiceCollection services)
    {
        services.AddScoped<LeituraDoContextoDasNotas>();
        services.AddScoped<AplicacaoDaDecisaoSobreNota>();
        services.AddScoped<ConsultaDasDecisoesPorAplicar>();
        services.AddScoped<ReenvioDaDecisaoSobreNotaDoProcesso>();
    }

    // O que a banca lê do recurso que julga: o texto, as respostas, os documentos e o arquivo.
    private static void AddConteudoDoRecursoDaBanca(IServiceCollection services)
    {
        services.AddScoped<RecursosReunidosNoJulgamento>();
        services.AddScoped<PessoasDosDocumentosDoRecurso>();
        services.AddScoped<LeituraDoCadastroContestado>();
        services.AddScoped<MontagemDoResultadoContestado>();
        services.AddScoped<IOrigemDoResultadoContestado, OrigemDoResultadoContestado>();
        services.AddScoped<MontagemDoResultadoContestadoDaClassificacao>();
        services.AddScoped<MontagemDoConteudoDoRecursoDaBanca>();
        services.AddScoped<ReexamesDoConteudoDaBanca>();
        services.AddScoped<AberturaDoArquivoDoRecursoDaBanca>();
    }
}
