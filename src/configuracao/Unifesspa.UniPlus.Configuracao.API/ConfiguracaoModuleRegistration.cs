namespace Unifesspa.UniPlus.Configuracao.API;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Configuracao.API.Errors;
using Unifesspa.UniPlus.Configuracao.API.Hateoas;
using Unifesspa.UniPlus.Configuracao.API.Rotinas;
using Unifesspa.UniPlus.Configuracao.Application;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Hateoas;

/// <summary>
/// Registro self-describing do módulo Configuracao para o composition root do
/// monólito modular. Reúne tudo que é específico do módulo — OpenAPI
/// doc, registro de erros de domínio, builders HATEOAS, permissões, Application
/// e Infrastructure.
///
/// O que é compartilhado entre módulos (Serilog, auth, CORS, cache, storage,
/// observabilidade, middleware, AddControllers, AddDomainErrorMapper, health
/// checks de infra) fica no host. O wiring do Wolverine (consolidado numa única
/// instância) também é responsabilidade do host. Mantém o módulo extraível:
/// um serviço próprio chamaria este mesmo método.
/// </summary>
public static class ConfiguracaoModuleRegistration
{
    public static IServiceCollection AddConfiguracaoModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        AddFronteiraHttp(services, configuration);

        AddServicosDoModulo(services, configuration);
        return services;
    }

    private static void AddServicosDoModulo(IServiceCollection services, IConfiguration configuration)
    {
        services.AddCatalogoDePermissoes<PermissaoConfiguracao>();
        services.AddConfiguracaoApplication();
        services.AddConfiguracaoInfrastructure();
        services.AddUniPlusArquivosVerificados();
        RegistrarRemocaoDeModelosPendentes(services, configuration);
        services.AddHostedService<SolicitacaoDaCopiaDosArquivosPendentesHostedService>();
    }

    private static void RegistrarRemocaoDeModelosPendentes(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RemocaoDeModelosPendentesOptions>()
            .Bind(configuration.GetSection(RemocaoDeModelosPendentesOptions.SectionName))
            .Validate(static o => o.Intervalo >= RemocaoDeModelosPendentesOptions.IntervaloMinimo && o.Intervalo <= RemocaoDeModelosPendentesOptions.IntervaloMaximo,
                "Configuracao:RemocaoDeModelosPendentes:Intervalo deve ficar entre um minuto e um dia.")
            .ValidateOnStart();
        Microsoft.Extensions.DependencyInjection.Extensions.ServiceCollectionDescriptorExtensions.TryAddScoped<RemocaoDeEnviosPendentesVencidos>(services);
        services.AddHostedService<RemocaoDeModelosPendentesVencidosHostedService>();
    }

    // OpenAPI 3.1 (ADR-0030), em /openapi/configuracao.json; erros de domínio do módulo (consumidos
    // por AddDomainErrorMapper, registrado uma vez no host); builders HATEOAS Level 1 (ADR-0029, UNI-REQ #587).
    private static void AddFronteiraHttp(IServiceCollection services, IConfiguration configuration)
    {
        services.AddUniPlusOpenApi(ConfiguracaoApiAssemblyMarker.ModuleName, configuration);

        services.AddSingleton<IDomainErrorRegistration>(new ConfiguracaoDomainErrorRegistration());

        AddLinksDaOferta(services);
        AddLinksDosDocumentosEDoAtendimento(services);
        AddLinksDoProcessoSeletivo(services);
        AddLinksDaClassificacao(services);
    }

    private static void AddLinksDaOferta(IServiceCollection services)
    {
        services.AddSingleton<IResourceLinksBuilder<CampusDto>, CampusLinksBuilder>();
        services.AddSingleton<IResourceLinksBuilder<LocalOfertaDto>, LocalOfertaLinksBuilder>();
        services.AddSingleton<IResourceLinksBuilder<CursoDto>, CursoLinksBuilder>();
        services.AddSingleton<IResourceLinksBuilder<OfertaCursoDto>, OfertaCursoLinksBuilder>();
        services.AddSingleton<IResourceLinksBuilder<TurmaDeIngressoDto>>(provider => new TurmaDeIngressoLinksBuilder(
            provider.GetRequiredService<LinkGenerator>(), provider.GetRequiredService<IHttpContextAccessor>()));
    }

    private static void AddLinksDosDocumentosEDoAtendimento(IServiceCollection services)
    {
        services.AddSingleton<IResourceLinksBuilder<TipoDocumentoDto>, TipoDocumentoLinksBuilder>();
        services.AddSingleton<IResourceLinksBuilder<CategoriaDocumentoDto>, CategoriaDocumentoLinksBuilder>();
        services.AddSingleton<IResourceLinksBuilder<TermoConsentimentoDto>, TermoConsentimentoLinksBuilder>();
        services.AddSingleton<IResourceLinksBuilder<TermoConsentimentoResumoDto>, TermoConsentimentoResumoLinksBuilder>();
        services.AddSingleton<IResourceLinksBuilder<CondicaoAtendimentoDto>, CondicaoAtendimentoLinksBuilder>();
        services.AddSingleton<IResourceLinksBuilder<RecursoAcessibilidadeDto>, RecursoAcessibilidadeLinksBuilder>();
        services.AddSingleton<IResourceLinksBuilder<TipoDeficienciaDto>, TipoDeficienciaLinksBuilder>();
    }

    private static void AddLinksDoProcessoSeletivo(IServiceCollection services)
    {
        services.AddSingleton<IResourceLinksBuilder<TipoFaseDto>>(provider => new TipoFaseLinksBuilder(
            provider.GetRequiredService<LinkGenerator>(), provider.GetRequiredService<IHttpContextAccessor>()));
        services.AddSingleton<IResourceLinksBuilder<PrecedenciaFaseDto>, PrecedenciaFaseLinksBuilder>();
        services.AddSingleton<IResourceLinksBuilder<TipoBancaDto>, TipoBancaLinksBuilder>();
        services.AddSingleton<IResourceLinksBuilder<TipoProcessoDto>, TipoProcessoLinksBuilder>();
        services.AddSingleton<IResourceLinksBuilder<TipoEtapaDto>, TipoEtapaLinksBuilder>();
        services.AddSingleton<IResourceLinksBuilder<TipoConceitoDto>, TipoConceitoLinksBuilder>();
        services.AddSingleton<IResourceLinksBuilder<CalendarioDiasUteisDto>, CalendarioDiasUteisLinksBuilder>();
        services.AddSingleton<IResourceLinksBuilder<CalendarioDiasUteisResumoDto>, CalendarioDiasUteisResumoLinksBuilder>();
    }

    private static void AddLinksDaClassificacao(IServiceCollection services)
    {
        services.AddSingleton<IResourceLinksBuilder<ModalidadeDto>, ModalidadeLinksBuilder>();
        services.AddSingleton<IResourceLinksBuilder<PesoAreaEnemDto>, PesoAreaEnemLinksBuilder>();
        services.AddSingleton<IResourceLinksBuilder<ReferenciaReservaDemograficaDto>, ReferenciaReservaDemograficaLinksBuilder>();
        services.AddSingleton<IResourceLinksBuilder<BaseLegalDoFadaDto>, BaseLegalDoFadaLinksBuilder>();
    }
}
