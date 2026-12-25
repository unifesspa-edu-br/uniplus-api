namespace Unifesspa.UniPlus.Ingresso.API;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Ingresso.API.Errors;
using Unifesspa.UniPlus.Ingresso.Application.Commands.Chamadas;
using Unifesspa.UniPlus.Ingresso.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Ingresso.Application.Permissoes;
using Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;
using Unifesspa.UniPlus.Ingresso.Infrastructure;

/// <summary>
/// Registro self-describing do módulo Ingresso para o composition root do
/// monólito modular. Reúne tudo que é específico do módulo — OpenAPI
/// doc, registro de erros de domínio, permissões, Application e Infrastructure.
///
/// O que é compartilhado entre módulos (Serilog, auth, CORS, cache, storage,
/// observabilidade, middleware, AddControllers, AddDomainErrorMapper, health
/// checks de infra) fica no host. O wiring do Wolverine (consolidado numa única
/// instância) também é responsabilidade do host. Mantém o módulo extraível:
/// um serviço próprio chamaria este mesmo método.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Design",
    "CA1515:Consider making public types internal",
    Justification = "Referenciado pelo composition root (host do monólito modular) fora deste assembly.")]
public static class IngressoModuleRegistration
{
    public static IServiceCollection AddIngressoModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        AddFronteiraHttp(services, configuration);

        // Permissões do módulo (ADR-0151): o enum entra no catálogo da aplicação e é conferido na subida.
        services.AddCatalogoDePermissoes<PermissaoIngresso>();

        services.AddConferenciaDoDtoAdministrativo(typeof(ConvocadoDaPropostaDto).Assembly);

        AddServicosDasChamadas(services);
        services.AddIngressoInfrastructure();

        return services;
    }

    private static void AddServicosDasChamadas(IServiceCollection services)
    {
        services.AddScoped<ConvocacaoDaChamada>();
        services.AddScoped<PublicacaoDaChamada>();
        services.AddScoped<AdiamentoDoEnvio>();
        services.AddScoped<ConsultaDasChamadas>();
        services.AddScoped<ConsultaDosConvocados>();
        services.AddScoped<MontagemDaProposta>();
        services.AddScoped<LeituraDaProposta>();
        services.AddScoped<ConsultaDaProposta>();
        services.AddScoped<DadosDosConvocados>();
        services.AddScoped<ConsultaDosConvocadosDaProposta>();
        services.AddScoped<ConsultaDosVinculosDaProposta>();
    }

    // O documento OpenAPI 3.1 em /openapi/ingresso.json (ADR-0030) e os erros de domínio, que o host registra uma vez.
    private static void AddFronteiraHttp(IServiceCollection services, IConfiguration configuration)
    {
        services.AddUniPlusOpenApi(IngressoApiAssemblyMarker.ModuleName, configuration);
        services.AddSingleton<IDomainErrorRegistration, IngressoDomainErrorRegistration>();
    }
}
