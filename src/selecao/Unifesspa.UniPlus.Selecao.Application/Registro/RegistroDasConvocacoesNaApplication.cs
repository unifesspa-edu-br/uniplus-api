namespace Unifesspa.UniPlus.Selecao.Application.Registro;

using Microsoft.Extensions.DependencyInjection;

using Services.Convocacoes;

public static class RegistroDasConvocacoesNaApplication
{
    public static IServiceCollection AddConvocacoesDaInscricao(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<AcessoAConvocacao>();
        return services;
    }
}
