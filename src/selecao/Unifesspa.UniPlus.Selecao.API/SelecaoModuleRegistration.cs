namespace Unifesspa.UniPlus.Selecao.API;

using Application.Services.ConfirmacaoDoEmail;

using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

using OpenTelemetry.Metrics;

using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Hateoas;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Selecao.API.Errors;
using Unifesspa.UniPlus.Selecao.API.Hateoas;
using Unifesspa.UniPlus.Selecao.API.Rotinas;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Registro;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Infrastructure;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Infrastructure.Observabilidade;

/// <summary>
/// Registro self-describing do módulo Selecao para o composition root do
/// monólito modular. Reúne tudo que é específico do módulo — OpenAPI
/// doc, registro de erros de domínio, builders HATEOAS, permissões, Application
/// e Infrastructure.
///
/// O que é compartilhado entre módulos (Serilog, auth, CORS, cache, storage,
/// observabilidade, middleware, AddControllers, AddDomainErrorMapper, health
/// checks de infra) fica no host. O wiring de Wolverine (ADR-0003/0004/0005) —
/// discovery de assembly e composição de routing — é setup de host/processo e
/// permanece no Program.cs. Mantém o módulo extraível: um serviço próprio
/// chamaria este mesmo método.
/// </summary>
public static class SelecaoModuleRegistration
{
    public static IServiceCollection AddSelecaoModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        RegistrarContratoHttp(services, configuration);
        RegistrarProvaPresencial(services, configuration);
        RegistrarConfirmacaoDoEmailDaBanca(services, configuration);
        RegistrarPermissoes(services);
        RegistrarAplicacaoEInfraestrutura(services);
        RegistrarRotinas(services, configuration);
        RegistrarEncaminhamentoAsBancas(services, configuration);
        RegistrarAvisoDaSessao(services, configuration);

        return services;
    }

    /// <summary>
    /// OpenAPI 3.1 (ADR-0030): documento nomeado por módulo, com os transformers Uni+, exposto em
    /// <c>/openapi/selecao.json</c>. Os erros de domínio do módulo são consumidos pelo <c>AddDomainErrorMapper</c>,
    /// registrado uma vez no host via <c>IEnumerable&lt;IDomainErrorRegistration&gt;</c>. O HATEOAS Level 1 (ADR-0029)
    /// tem um builder de <c>_links</c> por recurso, singleton porque encapsula só um <c>LinkGenerator</c> (também
    /// singleton) e é função pura.
    /// </summary>
    private static void RegistrarContratoHttp(IServiceCollection services, IConfiguration configuration)
    {
        services.AddUniPlusOpenApi(SelecaoApiAssemblyMarker.ModuleName, configuration);
        RegistrarEsquemaDoDocumentoNaOpenApi(services);
        services.AddSingleton<IDomainErrorRegistration, SelecaoDomainErrorRegistration>();
        services.AddSingleton<IResourceLinksBuilder<ObrigatoriedadeLegalDto>, ObrigatoriedadeLegalLinksBuilder>();
        services.AddSingleton<IResourceLinksBuilder<MotivoDeDecisaoDto>, MotivoDeDecisaoLinksBuilder>();
        services.AddSingleton<IResourceLinksBuilder<ProcessoSeletivoDto>, ProcessoSeletivoLinksBuilder>();
        services.AddSingleton<IResourceLinksBuilder<RascunhoDeProcessoSeletivoResumoDto>, RascunhoDeProcessoSeletivoResumoLinksBuilder>();
        services.AddSingleton<IResourceLinksBuilder<IndicadoresDoProcessoDto>, IndicadoresDoProcessoLinksBuilder>();
        services.AddSingleton<IResourceLinksBuilder<DistribuicoesDoProcessoDto>, DistribuicoesDoProcessoLinksBuilder>();
        services.AddSingleton<IResourceLinksBuilder<RegraCatalogoDto>, RegraCatalogoLinksBuilder>();
    }

    /// <summary>
    /// O esquema do documento de configuração entra como componentes só no documento OpenAPI do módulo Seleção: os
    /// demais documentos não o descrevem.
    /// </summary>
    private static void RegistrarEsquemaDoDocumentoNaOpenApi(IServiceCollection services)
    {
        services.AddSingleton<EsquemaDoDocumentoNaOpenApi>();
        services.Configure<OpenApiOptions>(
            SelecaoApiAssemblyMarker.ModuleName,
            opcoes => opcoes.AddDocumentTransformer<EsquemaDoDocumentoNaOpenApi>());
    }

    /// <summary>
    /// O enum de permissões do módulo entra no catálogo da aplicação e é conferido na subida (ADR-0151).
    /// </summary>
    private static void RegistrarPermissoes(IServiceCollection services)
    {
        services.AddCatalogoDePermissoes<PermissaoSelecao>();
    }

    private static void RegistrarAplicacaoEInfraestrutura(IServiceCollection services)
    {
        services.AddSelecaoApplication();
        services.AddSelecaoInfrastructure();
        services.AddConferenciaDoDtoAdministrativo(typeof(InscricaoAdministrativaDto).Assembly);
    }

    /// <summary>
    /// Rotina periódica que remove os envios de arquivo pendentes vencidos. Registrada depois das migrations e com a
    /// primeira execução um intervalo após a partida; os hosts de teste a removem pelo tipo base (<c>ApiFactoryBase</c>).
    /// A seção é opcional: sem ela vale o padrão.
    /// </summary>
    private static void RegistrarRemocaoDeArquivosPendentes(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RemocaoDeArquivosPendentesOptions>()
            .Bind(configuration.GetSection(RemocaoDeArquivosPendentesOptions.SectionName))
            .Validate(
                static options => options.Intervalo >= RemocaoDeArquivosPendentesOptions.IntervaloMinimo
                    && options.Intervalo <= RemocaoDeArquivosPendentesOptions.IntervaloMaximo,
                $"{RemocaoDeArquivosPendentesOptions.SectionName}:Intervalo deve ficar entre {RemocaoDeArquivosPendentesOptions.IntervaloMinimo} e {RemocaoDeArquivosPendentesOptions.IntervaloMaximo}.")
            .ValidateOnStart();
        services.AddHostedService<RemocaoDeArquivosPendentesVencidosHostedService>();
    }

    // Sem a seção, o código não é enviado nem exigido; valor desconhecido impede a partida.
    private static void RegistrarConfirmacaoDoEmailDaBanca(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ConfirmacaoDoEmailDaBancaOptions>()
            .Bind(configuration.GetSection(ConfirmacaoDoEmailDaBancaOptions.SectionName))
            .ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor
            .Singleton<IValidateOptions<ConfirmacaoDoEmailDaBancaOptions>, ConfirmacaoDoEmailDaBancaOptionsValidator>());
        // Vale também com a confirmação indisponível: desligá-la não pode deixar resumos gravados.
        services.AddHostedService<RemocaoDosResumosDeCodigoVencidosHostedService>();
    }

    private static void RegistrarProvaPresencial(IServiceCollection services, IConfiguration configuration) =>
        services.AddOptions<ProvaPresencialOptions>()
            .Bind(configuration.GetSection(ProvaPresencialOptions.SectionName))
            .Validate(static opcoes => opcoes.LimiteDeMunicipios > 0, "O limite de municípios deve ser positivo.")
            .ValidateOnStart();

    private static void RegistrarRemocaoDosLimitesDeConsultaVencidos(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RemocaoDosLimitesDeConsultaVencidosOptions>()
            .Bind(configuration.GetSection(RemocaoDosLimitesDeConsultaVencidosOptions.SectionName))
            .Validate(
                static options => options.Intervalo >= RemocaoDosLimitesDeConsultaVencidosOptions.IntervaloMinimo
                    && options.Intervalo <= RemocaoDosLimitesDeConsultaVencidosOptions.IntervaloMaximo,
                $"{RemocaoDosLimitesDeConsultaVencidosOptions.SectionName}:Intervalo deve ficar entre {RemocaoDosLimitesDeConsultaVencidosOptions.IntervaloMinimo} e {RemocaoDosLimitesDeConsultaVencidosOptions.IntervaloMaximo}.")
            .ValidateOnStart();
        services.AddHostedService<RemocaoDosLimitesDeConsultaVencidosHostedService>();
    }

    private static void RegistrarEncaminhamentoAsBancas(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<EncaminhamentoAsBancasOptions>()
            .Bind(configuration.GetSection(EncaminhamentoAsBancasOptions.SectionName))
            .Validate(static opcoes => opcoes.Validas,
                $"{EncaminhamentoAsBancasOptions.SectionName} aceita Intervalo de pelo menos {EncaminhamentoAsBancasOptions.IntervaloMinimo} e TamanhoDaPagina positivo.")
            .ValidateOnStart();
        services.AddHostedService<EncaminhamentosPendentesHostedService>();
        services.AddHostedService<RecursosSemBancaHostedService>();
    }

    // Sem o endereço o aviso fica indisponível; um endereço informado deve ser válido.
    private static void RegistrarAvisoDaSessao(IServiceCollection services, IConfiguration configuration)
    {
        services.ConfigureOpenTelemetryMeterProvider(static (sp, builder) =>
            builder.AddMeter(sp.GetRequiredService<MetricasDoAvisoDaSessao>().Medidor.Name));
        services.AddOptions<AvisoDaSessaoOptions>()
            .Bind(configuration.GetSection(AvisoDaSessaoOptions.SectionName))
            .Validate(
                static opcoes => opcoes.ConfiguracaoValida,
                $"{AvisoDaSessaoOptions.SectionName}:EnderecoDosAgendamentos deve ser uma URL absoluta http ou https, sem parâmetros nem fragmento.")
            .ValidateOnStart();
    }

    private static void RegistrarRotinas(IServiceCollection services, IConfiguration configuration)
    {
        RegistrarRemocaoDeArquivosPendentes(services, configuration);
        RegistrarReconciliacaoDaVerificacao(services, configuration);
        RegistrarEncerramentoDoPrazo(services, configuration);
        RegistrarPrazoDaGeracaoDoDocumentoDoResultado(services, configuration);
        RegistrarRemocaoDosLimitesDeConsultaVencidos(services, configuration);
        RegistrarRepublicacaoDosRecursosSemJulgamento(services, configuration);
        RegistrarAvisoDaPreAnalise(services, configuration);
    }

    private static void RegistrarAvisoDaPreAnalise(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AvisoDePreAnaliseSemConclusaoOptions>()
            .Bind(configuration.GetSection(AvisoDePreAnaliseSemConclusaoOptions.SectionName))
            .Validate(
                static options => options.Intervalo >= AvisoDePreAnaliseSemConclusaoOptions.IntervaloMinimo
                    && options.SegundaAntecedencia > TimeSpan.Zero
                    && options.PrimeiraAntecedencia > options.SegundaAntecedencia,
                $"{AvisoDePreAnaliseSemConclusaoOptions.SectionName}: intervalo mínimo de {AvisoDePreAnaliseSemConclusaoOptions.IntervaloMinimo}, antecedências positivas e a primeira maior que a segunda.")
            .ValidateOnStart();
        services.AddHostedService<AvisoDePreAnaliseSemConclusaoHostedService>();
    }

    private static void RegistrarPrazoDaGeracaoDoDocumentoDoResultado(IServiceCollection services, IConfiguration configuration) =>
        services.AddOptions<GeracaoDoDocumentoDoResultadoOptions>()
            .Bind(configuration.GetSection(GeracaoDoDocumentoDoResultadoOptions.SectionName))
            .Validate(
                static options => options.PrazoMaximo >= GeracaoDoDocumentoDoResultadoOptions.PrazoMinimoAceito
                    && options.PrazoMaximo <= GeracaoDoDocumentoDoResultadoOptions.PrazoMaximoAceito,
                $"{GeracaoDoDocumentoDoResultadoOptions.SectionName}:PrazoMaximo deve ficar entre {GeracaoDoDocumentoDoResultadoOptions.PrazoMinimoAceito} e {GeracaoDoDocumentoDoResultadoOptions.PrazoMaximoAceito}.")
            .ValidateOnStart();

    private static void RegistrarReconciliacaoDaVerificacao(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ReconciliacaoDaVerificacaoOptions>()
            .Bind(configuration.GetSection(ReconciliacaoDaVerificacaoOptions.SectionName))
            .Validate(
                static options => options.Prazo >= ReconciliacaoDaVerificacaoOptions.PrazoMinimo
                    && options.PrazoMaximo >= options.Prazo
                    && options.Intervalo >= ReconciliacaoDaVerificacaoOptions.IntervaloMinimo
                    && options.TamanhoDoLote > 0,
                $"{ReconciliacaoDaVerificacaoOptions.SectionName}: Prazo de pelo menos {ReconciliacaoDaVerificacaoOptions.PrazoMinimo} e PrazoMaximo não menor que ele, Intervalo de pelo menos {ReconciliacaoDaVerificacaoOptions.IntervaloMinimo} e TamanhoDoLote positivo.")
            .ValidateOnStart();
        services.AddHostedService<ReconciliacaoDaVerificacaoHostedService>();
        services.AddMedidasDaVerificacaoDosArquivos();
    }
    private static void RegistrarEncerramentoDoPrazo(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<EncerramentoDoPrazoOptions>()
            .Bind(configuration.GetSection(EncerramentoDoPrazoOptions.SectionName))
            .Validate(static options => options.Intervalo >= EncerramentoDoPrazoOptions.IntervaloMinimo && options.TamanhoDoLote > 0,
                $"{EncerramentoDoPrazoOptions.SectionName}: intervalo mínimo de {EncerramentoDoPrazoOptions.IntervaloMinimo} e tamanho do lote positivo.")
            .ValidateOnStart();
        services.AddHostedService<EncerramentoDoPrazoHostedService>();
        services.AddSingleton<MetricasDasFalhasDeLeituraDosPrazos>();
        services.ConfigureOpenTelemetryMeterProvider(static (sp, builder) =>
            builder.AddMeter(sp.GetRequiredService<MetricasDasFalhasDeLeituraDosPrazos>().Medidor.Name));
        services.AddHostedService<EncerramentoDoPrazoDasConvocacoesHostedService>();
    }

    private static void RegistrarRepublicacaoDosRecursosSemJulgamento(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RepublicacaoDosRecursosSemJulgamentoOptions>()
            .Bind(configuration.GetSection(RepublicacaoDosRecursosSemJulgamentoOptions.SectionName))
            .Validate(
                static options => options.Intervalo >= RepublicacaoDosRecursosSemJulgamentoOptions.IntervaloMinimo
                    && options.IdadeMinima > TimeSpan.Zero && options.Limite > 0,
                $"{RepublicacaoDosRecursosSemJulgamentoOptions.SectionName}: intervalo mínimo de {RepublicacaoDosRecursosSemJulgamentoOptions.IntervaloMinimo}, idade mínima e limite positivos.")
            .ValidateOnStart();
        services.AddHostedService<RepublicacaoDosRecursosSemJulgamentoHostedService>();
        RegistrarMedidorDosRecursosSemJulgamento(services);
    }

    // O medidor nasce antes do provedor de métricas: a série existe desde a primeira coleta.
    private static void RegistrarMedidorDosRecursosSemJulgamento(IServiceCollection services)
    {
        services.AddSingleton<MetricasDosRecursosSemJulgamento>();
        services.ConfigureOpenTelemetryMeterProvider(static (sp, builder) =>
            builder.AddMeter(sp.GetRequiredService<MetricasDosRecursosSemJulgamento>().Medidor.Name));
    }
}
