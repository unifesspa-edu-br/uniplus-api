namespace Unifesspa.UniPlus.Configuracao.Application;

using FluentValidation;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;
using Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;
using Unifesspa.UniPlus.Configuracao.Application.Commands.OfertasCurso;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ProtecaoDoCatalogo;
using Unifesspa.UniPlus.Configuracao.Application.Commands.TiposDocumento;
using Unifesspa.UniPlus.Configuracao.Application.Queries.ModelosFormulario;

/// <summary>
/// Registra recursos da camada Application do módulo Configuracao: os validators FluentValidation do assembly, os
/// serviços de gravação e de conferência que os handlers de escrita recebem prontos (tipos de documento, dados do
/// candidato, ofertas de curso e opções do cadastro institucional da simulação do modelo de formulário) e os do circuito
/// de aprovação da proteção do catálogo de tipos de documento e de dados do candidato.
/// </summary>
public static class ConfiguracaoApplicationServiceRegistration
{
    public static IServiceCollection AddConfiguracaoApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddValidatorsFromAssembly(typeof(ConfiguracaoApplicationServiceRegistration).Assembly);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IFinalidadesDeEmailDoModulo, FinalidadesDeEmailDaConfiguracao>());

        return services
            .AddConviteDeAssinante()
            .AddServicosDeEscrita()
            .AddServicosDoCircuitoDaProtecao();
    }

    // O endereço do convite vem da configuração e é conferido ao subir a aplicação.
    private static IServiceCollection AddConviteDeAssinante(this IServiceCollection services)
    {
        services.AddOptions<OpcoesDoConviteDeAssinante>()
            .Configure<IConfiguration>(static (opcoes, configuracao) =>
                opcoes.BaseUrl = configuracao[$"{OpcoesDoConviteDeAssinante.Secao}:{nameof(OpcoesDoConviteDeAssinante.BaseUrl)}"] ?? string.Empty)
            .ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<OpcoesDoConviteDeAssinante>, ValidadorDasOpcoesDoConviteDeAssinante>());
        return services.AddScoped<ConviteDeAceiteDoAssinante>();
    }

    private static IServiceCollection AddServicosDeEscrita(this IServiceCollection services) =>
        services
            .AddScoped<AlteracaoConferidaDoDado>()
            .AddScoped<ConferenciaDasReferenciasDaOferta>()
            .AddScoped<GravacaoDoTipoDocumento>()
            .AddScoped<OpcoesDoCadastroInstitucional>();

    private static IServiceCollection AddServicosDoCircuitoDaProtecao(this IServiceCollection services) =>
        services
            .AddScoped<AceiteDaRecomendacaoDoTipo>()
            .AddScoped<ItensSobAprovacao>()
            .AddScoped<SolicitacaoDaProtecaoDoCatalogo>()
            .AddScoped<DecisaoNaProtecaoDoCatalogo>()
            .AddScoped<ManifestacaoNaProtecaoDoCatalogo>();
}
