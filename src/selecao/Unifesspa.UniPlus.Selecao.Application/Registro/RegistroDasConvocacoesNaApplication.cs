namespace Unifesspa.UniPlus.Selecao.Application.Registro;

using Contracts;

using Microsoft.Extensions.DependencyInjection;

using Services.Comprovantes;
using Services.Convocacoes;
using Services.ManifestacoesDeInteresse;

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
        services.AddScoped<IConsultaDaManifestacaoParaChamada, ConsultaDaManifestacaoParaChamada>();
        return services;
    }

    private static IServiceCollection AddEnvioDaConvocacao(this IServiceCollection services)
    {
        services.AddScoped<InicioDoEnvioNaConvocacao>();
        services.AddScoped<ConferenciaDoEnvioDaConvocacao>();
        services.AddScoped<CadastroEmAnaliseNaConvocacao>();
        services.AddScoped<PreAnaliseNoResumo>();
        services.AddScoped<RegistroDoEnvioDaConvocacao>();
        services.AddScoped<EnvioDoFormularioDaConvocacao>();
        services.AddScoped<ResumosDasConvocacoes>();
        services.AddScoped<PrazosAEncerrarDasConvocacoes>();
        return services;
    }
}
