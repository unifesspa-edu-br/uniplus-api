namespace Unifesspa.UniPlus.Selecao.Infrastructure;

using AcessoAoGoogle;

using ApiAcademica;

using Authorization;

using Canonicalization;

using Classificacao;

using DocumentoDaConfiguracao;

using Domain.Interfaces;

using ExternalServices;

using Geo;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

using Pagination;

using Persistence;
using Persistence.Cryptography;
using Persistence.Interceptors;
using Persistence.Readers;
using Persistence.Repositories;

using Readers;

using SalasPorVideo;

using Seguranca;

using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Storage;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Contracts;

public static class SelecaoInfrastructureRegistration
{
    private static void AddProcessoSeletivoEAsLeiturasDaVersaoPublicada(this IServiceCollection services)
    {
        services.Replace(ServiceDescriptor.Scoped<IDesignacaoDeBanca, ConsultaDasDesignacoesNaBanca>());
        services.AddScoped<IPaginadorEmMemoria, PaginadorEmMemoria>();
        services.AddScoped<IProcessoSeletivoRepository, ProcessoSeletivoRepository>();
        services.AddScoped<IComposicaoDaBancaRepository, ComposicaoDaBancaRepository>();
        services.AddScoped<ICifradorDeTextoSensivel, CifradorDeTextoSensivel>();
        services.AddScoped<ICifradorDoParecer, CifradorDoParecer>();
        services.AddScoped<IAtuacoesDaPessoaNasBancas, AtuacoesDaPessoaNasBancas>();
        services.AddScoped<IMinhasDesignacoes, MinhasDesignacoes>();
        services.AddScoped<IConsultaDaComposicaoDasBancas, ConsultaDaComposicaoDasBancas>();
        services.AddScoped<IUnidadeDaFaseNaVersaoVigente, UnidadeDaFaseNaVersaoVigente>();
        services.AddUnidadesDoProcessoEDasBancas();
        services.AddScoped<IFasesIniciadasDoProcesso, FasesIniciadasDoProcesso>();
        services.AddScoped<IAtosPraticadosPelasBancas, AtosPraticadosPelasBancas>();
        services.AddScoped<IFonteDaAvaliacaoIniciadaNoLugar, FonteDaAvaliacaoDaHomologacao>();
        services.AddLeitoresDoAcompanhamentoDoProcesso();
    }

    private static void AddPortariasDeDesignacao(this IServiceCollection services)
    {
        services.AddScoped<IContatoDaPessoaNoProcessoRepository, ContatoDaPessoaNoProcessoRepository>();
        services.AddScoped<IPortariaDeDesignacaoRepository, PortariaDeDesignacaoRepository>();
        services.AddScoped<ITermoAssinadoDaBancaRepository, TermoAssinadoDaBancaRepository>();
    }

    // A unidade dona do processo e a que cuida das bancas, que decidem o acesso onde a unidade da fase não decide.
    private static void AddUnidadesDoProcessoEDasBancas(this IServiceCollection services)
    {
        services.AddScoped<IUnidadeDonaDoProcesso, UnidadeDonaDoProcesso>();
        services.AddScoped<IUnidadeDasBancasNaVersaoVigente, UnidadeDasBancasNaVersaoVigente>();
    }

    // Scoped por simetria com SoftDelete/Auditable: depende do IUserContext scoped para preencher snapshot_by. A
    // SelecaoContribuicao o acrescenta às opções do contexto.
    private static void AddInterceptorDoHistoricoDasObrigatoriedades(this IServiceCollection services) =>
        services.AddScoped<ObrigatoriedadeLegalHistoricoInterceptor>();

    private static void AddCertameDivulgadoESnapshotDaVersao(this IServiceCollection services)
    {
        // Projeção pública do certame: a tabela cuja existência de linha é a publicidade.
        services.AddScoped<ICertameDivulgadoRepository, CertameDivulgadoRepository>();
        services.AddScoped<ISnapshotPublicacaoCanonicalizer, SnapshotPublicacaoCanonicalizer>();
        services.AddScoped<IRegistroCodecsEnvelope, EnvelopeCodec>();
    }

    private static void AddRepositoriosDoModulo(this IServiceCollection services)
    {
        services.AddScoped<IObrigatoriedadeLegalRepository, ObrigatoriedadeLegalRepository>();
        services.AddScoped<IDecisoesDaHomologacaoRepository, DecisoesDaHomologacaoRepository>();
        services.AddCalculoDaClassificacao();
        services.AddScoped<IDecisoesDoConflitoDoInepRepository, DecisoesDoConflitoDoInepRepository>();
        services.AddScoped<IMotivoDeDecisaoRepository, MotivoDeDecisaoRepository>().AddScoped<IMotivoDeDecisaoDoProcessoRepository, MotivoDeDecisaoDoProcessoRepository>();
        services.AddPublicacaoDosAtos();
        services.AddScoped<IFormaDeEncaminhamentoRepository, FormaDeEncaminhamentoRepository>();

        services.AddScoped<IRascunhoDeProcessoSeletivoRepository, RascunhoDeProcessoSeletivoRepository>();
        services.AddInscricoesEPrazos();
        services.AddCadastrosDasBancas();
        services.AddManifestacaoDeInteresse();
        services.AddPrazosERecursos();
    }

    private static void AddPublicacaoDosAtos(this IServiceCollection services)
    {
        services.AddScoped<IDocumentoAPublicarRepository, DocumentoAPublicarRepository>();
        services.AddScoped<IAtoDoProcessoRepository, AtoDoProcessoRepository>();
        services.AddScoped<IPrazoDeRecursoRepository, PrazoDeRecursoRepository>();
    }

    private static void AddPareceresDaClassificacao(this IServiceCollection services)
    {
        services.AddScoped<IPareceresDaClassificacaoRepository, PareceresDaClassificacaoRepository>();
        services.AddScoped<ILeitorDasInscricoesNoCalculo, LeitorDasInscricoesNoCalculo>();
        services.AddScoped<IFonteDaAvaliacaoIniciadaNoLugar, FonteDaAvaliacaoDaClassificacao>();
        services.AddScoped<IApontamentosDeErroRepository, ApontamentosDeErroRepository>();
    }

    private static void AddRespostasDaInscricao(this IServiceCollection services)
    {
        services.AddScoped<RespostasCifradasLidas>();
        services.AddScoped<ValorGravadoDaResposta>();
        services.AddScoped<INomesDasInscricoes, NomesDasInscricoes>();
        services.AddGravacaoDoEnvio();
        services.AddScoped<IDocumentosDoResultadoRepository, DocumentosDoResultadoRepository>();
        services.AddScoped<IGravacaoEmTransacaoCurta, GravacaoEmTransacaoCurta>();
    }

    // O que o envio de um formulário grava junto com as respostas.
    private static void AddGravacaoDoEnvio(this IServiceCollection services)
    {
        services.AddScoped<IAplicacaoDaCorrecaoNoEnvio, AplicacaoDaCorrecaoNoEnvio>();
        services.AddScoped<IVinculoDosDocumentosNoEnvio, VinculoDosDocumentosNoEnvio>();
        services.AddScoped<HistoricoDasRespostasNoEnvio>();
    }

    private static void AddCadastrosDasBancas(this IServiceCollection services)
    {
        services.AddScoped<IAvaliacoesDaConvocacaoRepository, AvaliacoesDaConvocacaoRepository>();
        services.AddScoped<IEncaminhamentosDaConvocacaoRepository, EncaminhamentosDaConvocacaoRepository>();
        services.AddScoped<IRascunhosDaConferenciaRepository, RascunhosDaConferenciaRepository>();
        services.AddScoped<IDesignacoesDeQuemAvaliaRepository, DesignacoesDeQuemAvaliaRepository>();
        services.AddScoped<IVotacoesDaAvaliacaoRepository, VotacoesDaAvaliacaoRepository>();
        services.AddScoped<IEscolhaDaListaDeConferenciaRepository, EscolhaDaListaDeConferenciaRepository>();
        services.AddScoped<IResultadosDasAvaliacoesRepository, ResultadosDasAvaliacoesRepository>();
        services.AddScoped<IJulgamentosDoDefinitivoRepository, JulgamentosDoDefinitivoRepository>();
        services.AddScoped<ICadastrosDaBancaReader, CadastrosDaBancaReader>();
        services.AddScoped<ILeitorDosEnviosDasInscricoes, LeitorDosEnviosDasInscricoes>();
        services.AddDadosDaBanca();
        services.AddAgendaDasBancas();
        services.AddScoped<IItensDoParecerPublicado, ItensDoParecerPublicado>();
    }

    private static void AddDadosDaBanca(this IServiceCollection services)
    {
        services.AddScoped<ICadastroDaBancaRepository, CadastroDaBancaRepository>();
        services.AddScoped<IParametrosDaEntrevistaRepository, ParametrosDaEntrevistaRepository>();
        services.AddScoped<ITrabalhoDasBancasReader, TrabalhoDasBancasReader>();
    }

    private static void AddAgendaDasBancas(this IServiceCollection services)
    {
        services.AddScoped<IAgendaDasBancasRepository, AgendaDasBancasRepository>();
        services.AddScoped<ISessoesDasConvocacoes, SessoesDasConvocacoes>();
        services.AddScoped<IAgendaDasBancasReader, AgendaDasBancasReader>();
        services.AddScoped<IReconciliacaoDosConvitesDaAgenda, ReconciliacaoDosConvitesDaAgenda>();
        services.AddScoped<ICifradorDeLinkDaSala, CifradorDeLinkDaSala>();
        services.AddScoped<IPareceresPublicadosDaInscricao, PareceresPublicadosDaInscricao>();
    }

    private static void AddInscricoesEPrazos(this IServiceCollection services)
    {
        services.AddDocumentosDaInscricao();
        services.AddScoped<IEnviosDeFormulario, EnviosDeFormulario>();
        services.AddScoped<IConclusoesDeFase, ConclusoesDeFase>();
        services.AddScoped<IInscricaoRepository, InscricaoRepository>();
        services.AddPreenchimentoDaConvocacao();
        services.AddScoped<ILeituraDaInscricaoComEnvios, InscricaoRepository>();
        services.AddScoped<IConsultasDaInscricaoDoDono, ConsultasDaInscricaoDoDono>();
        services.AddScoped<IHistoricoDaInscricaoRepository, HistoricoDaInscricaoRepository>();
        services.AddScoped<ILeitorDasInscricoesParticipantes, LeitorDasInscricoesParticipantes>();
        services.AddScoped<ILeitorDasRespostasDasInscricoes, LeitorDasRespostasDasInscricoes>();
        services.AddScoped<IGravacaoDosDadosCalculados, GravacaoDosDadosCalculados>();
        services.AddScoped<IEncerramentoDoPrazoRepository, EncerramentoDoPrazoRepository>();
        services.AddScoped<IComprovanteDaInscricaoRepository, ComprovanteDaInscricaoRepository>();
        services.AddScoped<IGeradorDeNumeroInscricao, GeradorDeNumeroInscricao>();
    }

    private static void AddDocumentosDaInscricao(this IServiceCollection services)
    {
        services.AddScoped<IDocumentoDaInscricaoRepository, DocumentoDaInscricaoRepository>();
        services.AddScoped<ICorrecaoPendenteRepository, CorrecaoPendenteRepository>();
        services.AddScoped<IHistoricoDosDocumentosNoEnvio, HistoricoDosDocumentosNoEnvio>();
    }

    private static void AddPrazosERecursos(this IServiceCollection services)
    {
        services.AddScoped<IRecursosApresentados, RecursosApresentadosRepository>();
        services.AddScoped<IJulgamentosDeRecurso, JulgamentosDeRecursoRepository>();
        services.AddScoped<INotasDaDecisaoDeRecurso, NotasDaDecisaoDeRecursoRepository>();
        services.AddScoped<IReexamesDosRecursos, ReexamesDosRecursosRepository>();
        services.AddScoped<IDocumentosDoRecurso, DocumentosDoRecursoRepository>();
        services.AddScoped<ITravaDaInscricao, TravaDaInscricao>();
        services.AddScoped<IResultadoDaPessoaNaClassificacao, ResultadoDaPessoaNaClassificacaoPublicado>();
    }

    private static void AddCalculoDaClassificacao(this IServiceCollection services)
    {
        services.AddScoped<ICalculosDaClassificacaoRepository, CalculosDaClassificacaoRepository>();
        services.AddPareceresDaClassificacao();
        services.AddScoped<ILeitorDoUltimoCalculoDaClassificacao, LeitorDoUltimoCalculoDaClassificacao>();
        services.AddScoped<ILeitorDosCalculosDaClassificacao, LeitorDosCalculosDaClassificacao>();
        services.AddScoped<ILeitorDoCalculoDasInscricoes, LeitorDoCalculoDasInscricoes>();
        services.AddScoped<ILeitorDoCalculoInteiro, LeitorDoCalculoInteiro>();
        services.AddScoped<ILeitorDasPessoasDoCurso, LeitorDasPessoasDoCurso>();
        services.AddScoped<ILeitorDasVagasDoCalculo, LeitorDasVagasDoCalculo>();
        services.AddScoped<ILeitorDasCorrecoesDoRecurso, LeitorDasCorrecoesDoRecurso>();
        services.AddScoped<IPublicacoesDoCalculoRepository, PublicacoesDoCalculoRepository>();
        services.AddScoped<ILeituraNoMesmoInstante, LeituraNoMesmoInstante>();
    }

    // O formulário da pessoa convocada e a resposta sobre o vínculo ativo dela, guardada por chamada.
    private static void AddPreenchimentoDaConvocacao(this IServiceCollection services)
    {
        services.AddScoped<IPreenchimentoDaConvocacaoRepository, PreenchimentoDaConvocacaoRepository>();
        services.AddScoped<IConsultasDeVinculoRepository, ConsultasDeVinculoRepository>();
    }

    private static void AddManifestacaoDeInteresse(this IServiceCollection services)
    {
        services.AddScoped<IPrazosDaManifestacaoDeInteresseRepository, PrazosDaManifestacaoDeInteresseRepository>();
        services.AddScoped<IManifestacoesDeInteresseRepository, ManifestacoesDeInteresseRepository>();
    }

    private static void AddPortasELeitoresDoModulo(this IServiceCollection services)
    {
        // Substitui a porta nula do host: a Seleção guarda as inscrições e responde ao impedimento do servidor inscrito.
        // Por fábrica, e não por tipo, porque o concreto é interno e o ponto de decisão é injetado por handlers de todos
        // os módulos (ADR-0098).
        services.Replace(ServiceDescriptor.Scoped<IInscricaoDoSujeitoNoProcesso>(
            static sp => new InscricaoDoSujeitoNoProcesso(sp.GetRequiredService<UniPlusDbContext>())));
        services.AddScoped<IResolvedorDaUnidadeResponsavel, ResolvedorDaUnidadeResponsavel>();
        services.AddScoped<ILancamentosDeNotaReader, LancamentosDeNotaReader>();
        services.AddScoped<IAvaliacoesDaEtapaReader, AvaliacoesDaEtapaReader>();
        services.AddScoped<IRegraCatalogoReader, RegraCatalogoReader>();
        services.AddScoped<IProcessosQueCitamCadastroReader, ProcessosQueCitamCadastroReader>();
        services.AddLeitoresDasInscricoesConvocadas();

        // O esquema do documento é montado uma vez, dos arquivos embutidos no assembly, e é compartilhado por todas as requisições.
        services.AddSingleton<IEsquemaDoDocumentoDaConfiguracao, EsquemaDoDocumentoDaConfiguracao>();
    }

    // O que o módulo das chamadas pergunta sobre as inscrições do processo.
    private static void AddLeitoresDasInscricoesConvocadas(this IServiceCollection services)
    {
        services.AddScoped<INumerosDasInscricoes, NumerosDasInscricoesReader>();
        services.AddScoped<IIdentificacaoDasInscricoes, IdentificacaoDasInscricoesReader>();
        services.AddScoped<IInscricoesPorNumeroReader, InscricoesPorNumeroReader>();
        services.AddScoped<ICpfsDasInscricoes, CpfsDasInscricoesReader>();
    }

    private static void AddLeitoresDoAcompanhamentoDoProcesso(this IServiceCollection services)
    {
        services.AddScoped<IIndicadoresDoProcessoReader, IndicadoresDoProcessoReader>();
        services.AddScoped<IDistribuicoesDoProcessoReader, DistribuicoesDoProcessoReader>();
        services.AddScoped<ILeitorDosDadosAtuaisDaImportacaoDasNotas, LeitorDosDadosAtuaisDaImportacaoDasNotas>();
    }

    private static void AddPortasDasNotasDoEnem(this IServiceCollection services)
    {
        services.AddScoped<IInscritosDaEdicaoDoEnem, InscritosDaEdicaoDoEnem>();
        services.AddScoped<ILeitorDasEdicoesDoEnem, LeitorDasEdicoesDoEnem>();
        services.AddScoped<ILeitorDaEvidenciaDoRetornoDoInep, LeitorDaEvidenciaDoRetornoDoInep>();
        services.AddScoped<ILeitorDosConflitosDoRetornoDoInep, LeitorDosConflitosDoRetornoDoInep>();
        services.AddScoped<IInscricoesAindaSemLinhaDoEnemReader, InscricoesAindaSemLinhaDoEnemReader>();
        services.AddScoped<CalculadorDoIndiceCegoDoCpf>();
        services.AddScoped<IIndiceCegoDoCpf>(static sp => sp.GetRequiredService<CalculadorDoIndiceCegoDoCpf>());
        services.AddScoped<ILoteDeNotasDoEnemRepository, LoteDeNotasDoEnemRepository>();
        services.AddScoped<IGeracaoDeEnvioAoInepRepository, GeracaoDeEnvioAoInepRepository>();
        services.AddScoped<IRecebimentoDeParteDoEnvioRepository, RecebimentoDeParteDoEnvioRepository>();
        services.AddScoped<IConfirmacoesDaImportacaoDasNotasRepository, ConfirmacoesDaImportacaoDasNotasRepository>();
    }

    private static void AddArmazenamentoDosArquivos(this IServiceCollection services)
    {
        services.AddSingleton(static sp =>
        {
            ArquivosVerificadosOptions candidato = sp.GetRequiredService<IOptions<ArquivosVerificadosOptions>>().Value;
            return new ArmazenamentoDoCandidato(
                StorageServiceCollectionExtensions.CriarStorageComCredencialPropria(sp, candidato.AccessKey, candidato.SecretKey));
        });
        services.AddScoped<IArquivoDoCandidatoStorage, ArquivoDoCandidatoStorageService>();
        services.AddScoped<IArquivosAApagarRepository, ArquivosAApagarRepository>();
        services.AddScoped<IConfirmacaoDoEmailDaBancaRepository, ConfirmacaoDoEmailDaBancaRepository>();
        services.AddScoped<IResumoDoCodigoDoEmail, ResumoDoCodigoDoEmail>();
        services.AddPortariasDeDesignacao();
    }

    private static void AddOpcoesDoModulo(this IServiceCollection services)
    {
        services.AddUniPlusArquivosVerificados();
        services.AddUniPlusArmazenamentoDosTermosDaBanca();
        services.AddOpcoesDaTravaDoProcesso();
        services.AddLimiteDeConsultasDeConta();
    }

    // Quantidade e duração vêm só da configuração do ambiente e são obrigatórias: a conferência na subida impede a API de subir sem elas.
    private static void AddLimiteDeConsultasDeConta(this IServiceCollection services)
    {
        services.AddOptions<LimiteDeConsultasDeContaOptions>()
            .BindConfiguration(LimiteDeConsultasDeContaOptions.SectionName)
            .ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<LimiteDeConsultasDeContaOptions>, LimiteDeConsultasDeContaOptionsValidator>());
        services.AddScoped<LimiteDeConsultasDeContaNoPostgres>();
        services.AddScoped<ILimiteDeConsultasDeConta>(static sp => sp.GetRequiredService<LimiteDeConsultasDeContaNoPostgres>());
        services.AddScoped<IRemocaoDosLimitesDeConsultaVencidos>(static sp => sp.GetRequiredService<LimiteDeConsultasDeContaNoPostgres>());
    }

    private static void AddOpcoesDaTravaDoProcesso(this IServiceCollection services) =>
        // Limite zero desligaria o lock_timeout do banco e a espera voltaria a ser sem fim: o pod falha no startup.
        services.AddOptions<TravaDoProcessoOptions>()
            .BindConfiguration(TravaDoProcessoOptions.SectionName)
            .Validate(
                TravaDoProcessoOptions.EhValida,
                "TravaDoProcesso:EsperaMaxima deve ser maior que zero e caber em milissegundos de 32 bits.")
            .ValidateOnStart();

    private static void AddIntegracoesExternasEAcervoPublico(this IServiceCollection services)
    {
        services.AddGeoClient();
        services.AddApiAcademicaClient();
        GeradorDePdf.GeradorDePdfRegistration.AddGeradorDePdf(services);
        services.AddSingleton<IGeradorDePlanilha, GeradorDePlanilha.GeradorDePlanilhaOds>();
        services.AddAcessoAoGoogle();
        services.AddSalasPorVideo();
        services.AddScoped<IGovBrAuthService, GovBrAuthService>();
        services.AddAcervoPublico();
    }

    // Acervo público (ADR-0132): a escrita, pela materialização da divulgação, e o endereço que
    // os contratos públicos divulgam. As opções vêm de AddUniPlusAcervoPublico, ligado no host
    // junto do storage.
    private static void AddAcervoPublico(this IServiceCollection services)
    {
        services.AddScoped<IAcervoPublico>(sp => new AcervoPublicoService(
            () => sp.GetRequiredService<IStorageService>(),
            sp.GetRequiredService<IOptions<ArquivosVerificadosOptions>>(),
            sp.GetRequiredService<IOptions<AcervoPublicoOptions>>()));
        services.AddSingleton<IEnderecoNoAcervoPublico, EnderecoNoAcervoPublico>();
    }

    /// <summary>
    /// Registra a infraestrutura do módulo Seleção: o interceptador do histórico das obrigatoriedades legais, os
    /// repositórios, os leitores e os serviços externos. O contexto e a unidade de trabalho vêm da persistência única do
    /// monólito.
    /// </summary>
    public static IServiceCollection AddSelecaoInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddInterceptorDoHistoricoDasObrigatoriedades();
        services.AddProcessoSeletivoEAsLeiturasDaVersaoPublicada();
        services.AddCertameDivulgadoESnapshotDaVersao();
        services.AddRepositoriosDoModulo();
        services.AddRespostasDaInscricao();
        services.AddPortasDasNotasDoEnem();
        services.AddPortasELeitoresDoModulo();
        services.AddArmazenamentoDosArquivos();
        services.AddOpcoesDoModulo();
        services.AddIntegracoesExternasEAcervoPublico();

        return services;
    }
}
