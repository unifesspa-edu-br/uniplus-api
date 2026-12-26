namespace Unifesspa.UniPlus.Selecao.Application.Registro;

using Microsoft.Extensions.DependencyInjection;

using Services;
using Services.ResultadoDaChamada;

/// <summary>Registra os serviços do resultado preliminar consolidado por chamada.</summary>
internal static class RegistroDoResultadoDaChamadaNaApplication
{
    internal static void AddResultadoDaChamada(this IServiceCollection services)
    {
        services.AddScoped<AcessoEmAlgumaFase>();
        services.AddScoped<ChamadasDoProcesso>();
        services.AddScoped<ItemDaChamada>();
        services.AddScoped<LocalizacaoDaChamada>();
        services.AddScoped<ConsultaDosResultadosPreliminares>();
        services.AddScoped<EnvioDosConvocados>();
        services.AddScoped<EncaminhamentoDosConvocados>();
        services.AddScoped<PrazoPrevistoDoRecurso>();
        services.AddScoped<ConferenciaDoResultadoPreliminar>();
        services.AddScoped<AnalisesDosConvocados>();
        services.AddScoped<ConferenciaDoQueImpedeOResultado>();
        services.AddScoped<ContagensDaChamada>();
        services.AddScoped<LeituraDosPareceresDosConvocados>();
        services.AddScoped<ParticipacaoDosConvocados>();
        services.AddScoped<PessoasDoResultadoPreliminar>();
    }
}
