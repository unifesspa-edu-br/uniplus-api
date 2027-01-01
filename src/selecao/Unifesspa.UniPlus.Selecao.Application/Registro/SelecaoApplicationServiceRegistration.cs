namespace Unifesspa.UniPlus.Selecao.Application.Registro;

using FluentValidation;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Services;
using Services.AcessoPelaBanca;
using Services.ConflitosDoInep;
using Services.ConsultaDaApuracao;
using Services.DecisaoDaHomologacao;
using Services.DocumentoDaConfiguracao;
using Services.ExportacaoDaVersaoPublicada;
using Services.ManifestacoesDeInteresse;
using Services.NotasDoEnem;
using Services.PessoasDoCalculo;
using Services.Portarias;
using Services.Rascunhos;
using Services.Rascunhos.Descricoes;
using Services.Recursos;
using Services.Retificacao;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Commands.ConflitosDoInep;
using Unifesspa.UniPlus.Selecao.Application.Commands.ManifestacoesDeInteresse;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Commands.ObrigatoriedadesLegais;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Queries.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.Services.ConfirmacaoDoEmail;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// Registra os validadores e serviços da camada Application do módulo Seleção,
/// incluindo a porta de permissão compartilhada com os demais módulos.
/// </summary>
public static class SelecaoApplicationServiceRegistration
{
    public static IServiceCollection AddSelecaoApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddValidatorsFromAssembly(typeof(SelecaoApplicationServiceRegistration).Assembly);
        AddConducaoDoProcesso(services);
        AddConfiguracaoDoProcesso(services);
        AddConferenciaDaObrigatoriedadeLegal(services);
        AddPublicacaoDoProcesso(services);
        services.AddInscricoesDaSelecao();
        AddNotasDoEnem(services);
        AddRemocaoDeArquivosPendentesVencidos(services);
        AddContribuicoesAosServicosComuns(services);
        services.AddBancasDaSelecao();

        return services;
    }

    private static void AddRemocaoDeArquivosPendentesVencidos(IServiceCollection services)
    {
        services.TryAddScoped<RemocaoDeEnviosPendentesVencidos>();
        services.AddScoped<RemocaoDosArquivosAApagar>();
        services.AddScoped<RemocaoDeArquivosPendentesVencidos>();
    }

    private static void AddContribuicoesAosServicosComuns(IServiceCollection services)
    {
        services.AddSingleton<IPortaDePermissaoPorPar, PortaDePermissaoPorPar<PermissaoSelecao>>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IFinalidadesDeEmailDoModulo, FinalidadesDeEmailDaSelecao>());
        AddConfirmacaoDoEmailDaBanca(services);
    }

    private static void AddConfirmacaoDoEmailDaBanca(IServiceCollection services)
    {
        services.AddOptions<ConfirmacaoDoEmailDaBancaOptions>();
        services.AddScoped<LeituraDaConfirmacaoDoEmail>();
        services.AddScoped<ExigenciaDoEmailConfirmado>();
        services.AddScoped<AcessoAoCodigoDoEmail>();
        services.AddScoped<EmissaoDoCodigoDoEmail>();
        services.AddScoped<PedidoDeCodigoDaConvocacao>();
        services.AddScoped<ConferenciaDoCodigoDaConvocacao>();
    }

    private static void AddConfiguracaoDoProcesso(IServiceCollection services)
    {
        AddCadastrosDosFormulariosEDosDocumentos(services);
        AddDefinicaoDoCronogramaDeFases(services);
        AddResolucaoDasDistribuicoesDeVagas(services);
        AddRascunhoDoProcessoSeletivo(services);
        AddCadastrosDoAtendimentoEspecializado(services);
    }

    private static void AddPublicacaoDoProcesso(IServiceCollection services)
    {
        services.AddScoped<IProjecaoDaVersaoPublicada, ProjecaoDaVersaoPublicada>();
        services.AddScoped<LeituraDoInstanteDoComando>();
        services.AddScoped<ConferenciaDoProcessoDivulgado>();
        services.AddScoped<AcessoAPublicacaoDaFase>();
        services.AddScoped<AcessoALeituraDasPublicacoes>();
        services.AddScoped<PublicacaoDoAtoDoProcesso>();
        AddPreparacaoDosAtos(services);
        AddDadosDasInscricoesEnviadas(services);
        AddPessoasDoCalculo(services);
        AddSituacaoDoCalculoDoItem(services);
        AddCalculoDaClassificacao(services);
        AddCongelamentoDaVersao(services);
        AddCopiaAoAcervo(services);
        AddAvaliacaoDaConformidade(services);
    }

    private static void AddConducaoDoProcesso(IServiceCollection services)
    {
        services.AddScoped<AcessoAoAcompanhamentoDoProcesso>();
        services.AddScoped<DefinicaoDoPrazoDaManifestacao>();
        services.AddScoped<LeituraDaManifestacaoDoCandidato>();
        services.AddScoped<ConfirmacaoDeInteresse>();
        services.AddScoped<ApresentacaoDaManifestacaoDoCandidato>();
        services.AddScoped<ConferenciaDaChamadaConsultada>();
        services.AddScoped<AcessoAsManifestacoesDaChamada>();
        services.AddScoped<LinhasDasManifestacoesDaChamada>();
    }

    private static void AddNotasDoEnem(IServiceCollection services)
    {
        services.AddScoped<ResolvedorDoEscopoDeNotasDoEnem>();
        services.AddScoped<LeitorDoEnvioDaEdicao>();
        services.AddScoped<LeitorDoEstadoDoRetornoNaParte>();
        services.AddScoped<RegistroDoRecebimentoDoRetorno>();
        services.AddScoped<ResolvedorDoAtoDaBancaDoInep>();
        services.AddScoped<ResolvedorDoAtoDaBancaDaHomologacao>();
        services.AddScoped<PreparacaoDaImportacaoDeNotas>();
        services.AddScoped<ImportacaoDasNotasDoEnem>();
        services.AddScoped<RecebimentoDoRetornoDoInep>();
        services.AddScoped<DetalheDoLoteDeNotasMontador>();
        services.AddScoped<AcessoAsInscricoesExibidas>();
        AddEnvioAoInep(services);
        AddConsultasDaImportacaoDasNotas(services);
    }

    private static void AddEnvioAoInep(IServiceCollection services)
    {
        services.AddScoped<AcessoAosIdentificadoresDoInscritoPeloInep>();
        services.AddScoped<GeracaoDoEnvioAoInep>();
        services.AddScoped<ArquivoDaParteDoEnvioAoInep>();
        services.AddScoped<ConfirmacaoDoFimDaImportacaoDasNotas>();
    }

    // Os cadastros do atendimento especializado guardam só as portas por construtor, e cada handler os recebe prontos, sem service location.
    private static void AddCadastrosDoAtendimentoEspecializado(IServiceCollection services) =>
        services.AddScoped<CadastrosDoAtendimentoEspecializado>();

    // O resolvedor guarda só as portas dos cadastros por construtor; o comando que grava a distribuição e a query que a
    // simula o recebem prontos, sem service location.
    private static void AddResolucaoDasDistribuicoesDeVagas(IServiceCollection services) =>
        services.AddScoped<ConfiguracaoDistribuicaoVagasResolver>();

    // Os cadastros que a aplicação de modelo e a definição dos documentos exigidos consultam guardam só as portas por
    // construtor, e cada handler os recebe prontos, sem service location.
    private static void AddCadastrosDosFormulariosEDosDocumentos(IServiceCollection services)
    {
        services.AddScoped<CadastrosDosDocumentosExigidos>();
        services.AddScoped<CadastrosDaAplicacaoDoModelo>();
    }

    // O serviço de definição e a montagem das fases não guardam estado de uma edição para outra: as portas entram
    // por construtor, e o handler recebe os dois prontos. A retirada dos motivos dos lugares que saem é comum ao
    // cronograma e às etapas.
    private static void AddDefinicaoDoCronogramaDeFases(IServiceCollection services)
    {
        services.AddScoped<MontagemDasFases>();
        services.AddScoped<MotivosDosLugaresQueSaem>();
        services.AddScoped<ConferenciaDosAssinantesDoCronograma>();
        services.AddScoped<DefinicaoDoCronogramaDeFases>();
        services.AddScoped<CadastrosDasEtapas>();
        services.AddScoped<DefinicaoDasEtapas>();
    }

    // A leitura do documento só guarda o esquema, que é singleton; os serviços que decidem acesso ou leem cadastro e repositório são do escopo,
    // e a leitura da configuração do documento recebe as portas dos cadastros por construtor, sem service location.
    private static void AddRascunhoDoProcessoSeletivo(IServiceCollection services)
    {
        AddLeituraDosCadastrosCitados(services);
        services.AddScoped<LeituraDaConfiguracaoDoDocumento>();
        services.AddSingleton<LeituraDoDocumentoDaConfiguracao>();
        services.AddSingleton<PreparacaoDoDocumentoDoRascunho>();
        services.AddScoped<UnidadeDoDocumentoDoRascunho>();
        services.AddScoped<BloqueioDoRascunhoDeProcessoSeletivo>();
        services.AddScoped<BloqueioDoProcessoSeletivo>();
        services.AddScoped<ConferenciaDaProvaPresencialDoDocumento>();
        AddAssinantesDoRascunho(services);
        services.AddScoped<DiagnosticoDoRascunho>();
        services.AddScoped<ConfiguracaoDoRascunhoAPublicar>();
        services.AddScoped<RegistroDoProcessoDoRascunho>();
        services.AddScoped<CadastroDoProcessoDoRascunho>();
        AddExportacaoDoRascunho(services);
    }

    private static void AddAssinantesDoRascunho(IServiceCollection services)
    {
        services.AddScoped<ConferenciaDosAssinantesDoDocumento>();
        services.AddScoped<ConsultaDosAssinantesElegiveisDoRascunho>();
    }

    private static void AddLeituraDosCadastrosCitados(IServiceCollection services)
    {
        services.AddScoped<LeituraDosCadastrosDaConfiguracaoCitados>();
        services.AddScoped<LeituraDosCadastrosDasVagasCitados>();
        services.AddScoped<LeituraDosDadosDoCandidatoCitados>();
        services.AddScoped<LeituraDasVersoesDeTermoCitadas>();
        services.AddScoped<LeituraDosCadastrosDoCatalogoCitados>();
        services.AddScoped<LeituraDosCadastrosDosMotivosCitados>();
        services.AddScoped<LeituraDosCadastrosCitados>();
    }

    private static void AddExportacaoDoRascunho(IServiceCollection services)
    {
        services.AddScoped<IDescricaoDeCadastro, DescricaoDeUnidades>();
        services.AddScoped<IDescricaoDeCadastro, DescricaoDeTiposDeProcesso>();
        services.AddScoped<IDescricaoDeCadastro, DescricaoDeTiposDeDocumento>();
        services.AddScoped<IDescricaoDeCadastro, DescricaoDeMotivosDeDecisao>();
        AddDescricoesDosCadastrosDaConfiguracao(services);
        services.AddScoped<IDescricaoDeCadastro, DescricaoDaParticipacaoDaReserva>();
        services.AddScoped<LeituraDasVagasDoRascunho>();
        services.AddScoped<DescricaoDaLocalidade>();
        services.AddScoped<ExportacaoDoRascunho>();
    }

    private static void AddDescricoesDosCadastrosDaConfiguracao(IServiceCollection services)
    {
        services.AddScoped<IDescricaoDeCadastro, DescricaoDeTiposDeFase>();
        services.AddScoped<IDescricaoDeCadastro, DescricaoDeTiposDeAto>();
        services.AddScoped<IDescricaoDeCadastro, DescricaoDeCategoriasDeDocumento>();
        services.AddScoped<IDescricaoDeCadastro, DescricaoDeTiposDeBanca>();
        services.AddScoped<IDescricaoDeCadastro, DescricaoDeTiposDeEtapa>();
        services.AddScoped<IDescricaoDeCadastro, DescricaoDeCondicoesDeAtendimento>();
        services.AddScoped<IDescricaoDeCadastro, DescricaoDeRecursosDeAcessibilidade>();
        services.AddScoped<IDescricaoDeCadastro, DescricaoDeTiposDeDeficiencia>();
        services.AddScoped<IDescricaoDeCadastro, DescricaoDeBasesLegaisDaFada>();
        services.AddScoped<IDescricaoDeCadastro, DescricaoDeMunicipiosDeProva>();
        services.AddScoped<IDescricaoDeCadastro, DescricaoDePesosPorAreaDoEnem>();
    }

    private static void AddPreparacaoDosAtos(IServiceCollection services)
    {
        services.AddScoped<ConferenciaDoTipoDeAto>();
        services.AddScoped<ConferenciaDoTipoDoAtoAvulso>();
        services.AddScoped<ConferenciaDoAtoCorrigido>();
        AddConferenciaDosDocumentosDoAto(services);
        services.AddScoped<PreparacaoDaPublicacaoDoAtoAvulso>();
        services.AddScoped<ConfiguracaoVigenteDoProcesso>();
        AddPublicacaoPelaFase(services);
        AddConflitosDoRetornoDoInep(services);
        AddCiclosEPrazosDeRecurso(services);
        services.AddResultadoDaChamada();
        AddDireitoDeRecorrer(services);
        AddApuracaoDaHomologacao(services);
    }

    private static void AddConferenciaDosDocumentosDoAto(IServiceCollection services)
    {
        services.AddScoped<DocumentosUtilizaveisNoAto>();
        services.AddScoped<AlcanceDosDocumentosAPublicar>();
        services.AddScoped<RegistroDaLeituraDoDocumentoDeAto>();
        services.AddScoped<ConferenciaDosDocumentosDoAto>();
        services.AddScoped<ConferenciaDoPedidoDoAto>();
    }

    private static void AddPublicacaoPelaFase(IServiceCollection services)
    {
        services.AddScoped<IAcessoNaFaseDoProcesso, AcessoNaFaseDoProcesso>();
        services.AddScoped<IFaseNaVersaoVigente, FaseNaVersaoVigenteDoProcesso>();
        services.AddScoped<IClassificacaoDefinitivaPublicada, ClassificacaoDefinitivaDoProcesso>();
        services.AddScoped<ConferenciaDoProdutoDoEdital>();
        services.AddScoped<ConferenciaDoTipoDoItem>();
        services.AddScoped<ConferenciaDaListaDoResultado>();
        services.AddScoped<PreparacaoDaPublicacaoDoProdutoDoEdital>();
        services.AddScoped<JulgamentosDosRecursosDosPreliminares>();
        services.AddScoped<ConferenciaDoItemDaConvocacao>();
        services.AddScoped<IAtoDaChamada, AtoDaChamada>();
    }

    private static void AddConflitosDoRetornoDoInep(IServiceCollection services)
    {
        services.AddScoped<ConfirmacaoDoConflitoPendente>();
        services.AddScoped<AvaliacoesVigentesDaEtapa>();
        services.AddScoped<ConsultaDosConflitosDoInep>();
        services.AddScoped<GravacaoDaDecisaoDoConflito>();
        services.AddScoped<OrquestradorDaDecisaoDoConflito>();
    }

    private static void AddCiclosEPrazosDeRecurso(IServiceCollection services)
    {
        services.AddScoped<CalculoDoPrazoDeRecurso>();
        services.AddScoped<DeclaracoesDeCicloNovoDasVersoes>();
        services.AddScoped<LeituraDosCiclosDosItens>();
        services.AddScoped<LeituraDoResultadoPublicado>();
        services.AddScoped<LeituraDoQueOsAtosMostram>();
        services.AddScoped<LeituraDoDefinitivoDaClassificacao>();
        services.AddScoped<ConferenciaDoPreliminarDaClassificacao>();
        services.AddScoped<RecursoContraOsItensPrevistos>();
        services.AddScoped<ConferenciaDosRecursosAntesDoDefinitivo>();
        services.AddScoped<ConferenciaDoUltimoCalculo>();
        services.AddScoped<ConferenciaDoCalculoNaPublicacao>();
    }

    private static void AddDireitoDeRecorrer(IServiceCollection services)
    {
        services.AddScoped<IDecisoesDaPessoaNoResultado, DecisoesDaPessoaNaClassificacao>();
        services.AddScoped<LeituraDaPessoaNasBancas>();
        services.AddScoped<IDecisoesDaPessoaNoResultado, DecisoesDaPessoaNaAnaliseDocumental>();
        services.AddScoped<IDecisoesDaPessoaNoResultado, DecisoesDaPessoaNaHeteroidentificacao>();
        services.AddScoped<IDecisoesDaPessoaNoResultado, DecisoesDaPessoaNaAvaliacaoBiopsicossocial>();
        services.AddScoped<DireitoDaPessoaDeRecorrer>();
    }

    private static void AddApuracaoDaHomologacao(IServiceCollection services)
    {
        services.AddScoped<ComparacaoDoParecer>();
        services.AddScoped<ResolvedorDaOcorrenciaDaHomologacao>();
        services.AddScoped<InscricoesDaApuracao>();
        services.AddScoped<AlcanceDaBancaNasInscricoes>();
        services.AddScoped<DisponibilidadeDasInscricoes>();
        services.AddScoped<ConferenciaDasInscricoesDaDecisao>();
        services.AddScoped<InscricoesDaBancaNaConsulta>();
        services.AddScoped<ApuradorDaConsulta>();
        services.AddScoped<ProjetorDaApuracao>();
        services.AddScoped<ApuracaoPaginadaDaHomologacao>();
        services.AddScoped<ConsultaDaApuracaoDaHomologacao>();
        services.AddScoped<ApuracaoDoEnquadramento>();
        services.AddScoped<IApuracaoDaHomologacao, ApuracaoDaHomologacao>();
    }

    private static void AddDadosDasInscricoesEnviadas(IServiceCollection services)
    {
        services.AddScoped<DatasDeReferenciaDasVersoesDivulgadas>();
        services.AddScoped<ResolucaoDosDadosDasInscricoes>();
        services.AddScoped<LeituraDasEntradasDaClassificacao>();
        services.AddScoped<LeituraDasNotasDaClassificacao>();
        services.AddScoped<LeituraDaConfirmacaoDaImportacaoDasNotas>();
        services.AddScoped<ResolvedorDoItemDaClassificacao>();
        services.AddScoped<ConferenciaDoCalculoDaClassificacao>();
        services.AddScoped<ConsultaDasPendenciasDoCalculo>();
        services.AddScoped<LeituraDaOcorrenciaDoItem>();
        services.AddScoped<ConsultaDosCalculosDaClassificacao>();
        services.AddScoped<ComparacaoDoCalculoComOsDadosAtuais>();
        services.AddScoped<ConsultaDaSituacaoDoCalculo>();
    }

    private static void AddSituacaoDoCalculoDoItem(IServiceCollection services)
    {
        services.AddScoped<LeituraDaConfirmacaoAEsperaDoCalculo>();
        services.AddScoped<SituacaoDoCalculoDoItem>();
    }

    private static void AddConsultasDaImportacaoDasNotas(IServiceCollection services)
    {
        services.AddScoped<LeituraDoResumoDaImportacaoDasNotas>();
        services.AddScoped<LeituraDaSituacaoDaImportacaoDasNotas>();
        services.AddScoped<ConsultaDaSituacaoDaImportacaoDasNotas>();
        services.AddScoped<ConsultaDoAndamentoDoCalculo>();
    }

    private static void AddCalculoDaClassificacao(IServiceCollection services)
    {
        services.AddScoped<GravacaoDoCalculoDaClassificacao>();
        services.AddScoped<CalculoDaClassificacaoDoItem>();
        services.AddScoped<CalculoDaClassificacaoAposAConfirmacao>();
        services.AddDocumentosDoResultado();
    }

    private static void AddPessoasDoCalculo(IServiceCollection services)
    {
        services.AddScoped<ProjetorDasPessoasDoCalculo>();
        services.AddScoped<LeituraDoCursoNoCalculo>();
        services.AddScoped<ConsultaDasPessoasDoCalculo>();
    }

    // A consulta de conformidade recebe a avaliação pronta, sem service location: as portas entram pelo construtor.
    private static void AddAvaliacaoDaConformidade(IServiceCollection services)
    {
        services.AddScoped<LeituraDaVersaoPublicadaDoPainel>();
        services.AddScoped<LeituraDosCadastrosDoPainel>();
        services.AddScoped<LeituraDosTiposDeAtoUnicosDoPainel>();
        services.AddScoped<LeituraDosAssinantesDaConfiguracao>();
        services.AddScoped<AvaliacaoDaConformidade>();
        services.AddScoped<AnaliseDaRetificacao>();
        services.AddScoped<ConferenciaDaAnaliseDaRetificacao>();
        services.AddScoped<AssinantesDasFasesNaAnalise>();
        services.AddScoped<RegistroDaLeituraDosAssinantes>();
        services.AddScoped<ConsultaDaConformidadeLegal>();
    }

    // A conferência dos campos e das referências de uma obrigatoriedade legal guarda só as portas por construtor, e
    // os handlers de criar e atualizar a recebem pronta, sem service location.
    private static void AddConferenciaDaObrigatoriedadeLegal(IServiceCollection services)
    {
        services.AddScoped<ReferenciasDoPredicado>();
        services.AddScoped<ConferenciaDaObrigatoriedadeLegal>();
    }

    // Os serviços que congelam uma versão (publicação e retificação de ato único) guardam só as
    // portas por construtor, e cada handler os recebe prontos, sem service location.
    private static void AddCongelamentoDaVersao(IServiceCollection services)
    {
        AddConferenciasDoCongelamento(services);
        AddLeiturasDaRetificacao(services);
        services.AddScoped<AplicacaoDoDocumentoDaRetificacao>();
        services.AddScoped<LeituraDoContextoDeContagemDePrazos>();
        services.AddScoped<LeituraDasRegrasCitadasNaConfiguracao>();
        services.AddScoped<LeituraDasPrecedenciasDosCadastros>();
        services.AddScoped<LeituraDosDadosDaExecucao>();
        services.AddScoped<ComparacaoComAVersaoBase>();
        services.AddScoped<ConferenciaDasCondicoesDaRetificacao>();
        services.AddScoped<MontagemDoCongelamento>();
        services.AddScoped<MontagemDaDivulgacao>();
        services.AddScoped<GravacaoDaVersaoCongelada>();
        services.AddScoped<CongelamentoDaVersao>();
        services.AddScoped<RetificarProcessoSeletivoCommandHandler.ServicosDaRetificacao>();
    }

    private static void AddLeiturasDaRetificacao(IServiceCollection services)
    {
        services.AddScoped<ExigenciasEFormulariosJaPublicados>();
        services.AddScoped<ReinclusoesDaRetificacao>();
        services.AddScoped<LeituraDasExigenciasDaRetificacao>();
        services.AddScoped<LeituraDasInclusoesDaRetificacao>();
        services.AddScoped<AcessoAsPortarias>();
        services.AddScoped<PortariasNaRetificacao>();
    }

    private static void AddConferenciasDoCongelamento(IServiceCollection services)
    {
        services.AddScoped<ConferenciaDoAtoEDoDocumento>();
        services.AddScoped<LeituraDoPedidoDaRetificacao>();
        services.AddScoped<LeituraDaBaseDaRetificacao>();
        services.AddScoped<LeituraDasVersoesPublicadas>();
        services.AddScoped<ConferenciaDoCatalogoEDaProtecao>();
        services.AddScoped<RecopiaAoCongelar>();
        services.AddScoped<ResolucaoDosTiposDeAtoUnicos>();
        services.AddScoped<ConferenciaDosAnexosDoEdital>();
        services.AddScoped<ConferenciaDeConformidadeLegal>();
        services.AddScoped<LeituraDosCadastrosDaConfiguracao>();
        services.AddScoped<ConferenciaDosDocumentosDaOperacao>();
        services.AddScoped<ConferenciaDaOperacaoAoCongelar>();
        services.AddScoped<ConferenciaDaConfiguracaoAoCongelar>();
        services.AddScoped<ConferenciaDosMunicipiosNoGeo>();
    }

    // A cópia dos documentos do ato ao acervo é o efeito posterior da publicação: o handler a recebe pronta, sem service location.
    private static void AddCopiaAoAcervo(IServiceCollection services)
    {
        services.AddScoped<AcervoDaDivulgacao>();
        services.AddScoped<CopiaDosDocumentosDoAto>();
    }
}
