namespace Unifesspa.UniPlus.Selecao.Application.Registro;

using Contracts;

using Microsoft.Extensions.DependencyInjection;

using Services.Comprovantes;
using Services.Convocacoes;

public static class RegistroDasConvocacoesNaApplication
{
    public static IServiceCollection AddConvocacoesDaInscricao(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<AcessoAConvocacao>();
        services.AddScoped<AvaliacaoDoFormularioDaConvocacao>();
        services.AddScoped<AberturaDoFormularioDaConvocacao>();
        services.AddScoped<PreviaDoFormularioDaConvocacao>();
        services.AddScoped<AberturaDoPreenchimentoDaConvocacao>();
        services.AddScoped<ConferenciaDoRascunhoDaConvocacao>();
        services.AddScoped<SalvamentoDoRascunhoDaConvocacao>();
        services.AddScoped<InicioDoEnvioNaConvocacao>();
        services.AddScoped<ArquivoEnviadoNaConvocacao>();
        services.AddScoped<ArquivosDoFormularioDaConvocacao>();
        services.AddScoped<MontadorDoComprovanteDaConvocacao>();
        return services.AddVerificacaoDoVinculo().AddEnvioDaConvocacao();
    }

    private static IServiceCollection AddVerificacaoDoVinculo(this IServiceCollection services)
    {
        services.AddScoped<ConsultaAoSistemaAcademico>();
        services.AddScoped<ConsultaDoVinculoPorChamada>();
        services.AddScoped<VerificacaoDoVinculoNaConvocacao>();
        services.AddScoped<ChamadaAVerificar>();
        services.AddScoped<VerificacaoDoVinculoDosConvocados>();
        services.AddScoped<IVinculoDosConvocados, VinculoDosConvocados>();
        services.AddScoped<IConsultaDoVinculoDasInscricoes, ConsultaDoVinculoDasInscricoes>();
        return services;
    }

    private static IServiceCollection AddEnvioDaConvocacao(this IServiceCollection services)
    {
        services.AddScoped<ConferenciaDoEnvioDaConvocacao>();
        services.AddScoped<RegistroDoEnvioDaConvocacao>();
        services.AddScoped<EnvioDoFormularioDaConvocacao>();
        services.AddScoped<ResumosDasConvocacoes>();
        services.AddScoped<PrazosAEncerrarDasConvocacoes>();
        return services;
    }
}
