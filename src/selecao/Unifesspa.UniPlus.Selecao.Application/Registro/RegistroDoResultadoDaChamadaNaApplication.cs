namespace Unifesspa.UniPlus.Selecao.Application.Registro;

using Commands.AtosDoProcesso;

using Microsoft.Extensions.DependencyInjection;

using Services;
using Services.ResultadoDaChamada;

/// <summary>Registra os serviços do resultado preliminar consolidado por chamada.</summary>
internal static class RegistroDoResultadoDaChamadaNaApplication
{
    internal static void AddResultadoDaChamada(this IServiceCollection services)
    {
        services.AddLocalizacaoDaChamada();
        services.AddParticipacaoDosConvocados();
        services.AddConsultasDoResultado();
        services.AddPublicacaoDoResultado();
    }

    private static void AddLocalizacaoDaChamada(this IServiceCollection services)
    {
        services.AddScoped<ChamadasDoProcesso>();
        services.AddScoped<ItemDaChamada>();
        services.AddScoped<LocalizacaoDaChamada>();
    }

    private static void AddParticipacaoDosConvocados(this IServiceCollection services)
    {
        services.AddScoped<EnvioDosConvocados>();
        services.AddScoped<EncaminhamentoDosConvocados>();
        services.AddScoped<AnalisesDosConvocados>();
        services.AddScoped<LeituraDosPareceresDosConvocados>();
        services.AddScoped<ParticipacaoDosConvocados>();
        services.AddScoped<LinhasDaListaDaChamada>();
        services.AddScoped<ContagensDaChamada>();
        services.AddScoped<ConferenciaDoQueImpedeOResultado>();
    }

    private static void AddConsultasDoResultado(this IServiceCollection services)
    {
        services.AddScoped<AcessoEmAlgumaFase>();
        services.AddScoped<ConsultaDosResultadosPreliminares>();
        services.AddScoped<PrazoPrevistoDoRecurso>();
        services.AddScoped<ConferenciaDoResultadoPreliminar>();
        services.AddScoped<ComplementoDaConferenciaDaChamada>();
        services.AddScoped<PublicacaoNaConferenciaDaChamada>();
        services.AddScoped<PessoasDoResultadoPreliminar>();
    }

    private static void AddPublicacaoDoResultado(this IServiceCollection services)
    {
        services.AddScoped<AcessoAPublicacaoDaChamada>();
        services.AddScoped<ConferenciaDoResultadoAPublicar>();
        services.AddScoped<ConferenciaDosPreliminaresDoDefinitivoDaChamada>();
        services.AddScoped<ConferenciaDaListaDaChamada>();
        services.AddScoped<PreparacaoDaPublicacaoDoResultadoDaChamada>();
        services.AddScoped<PreparacaoDaPublicacaoDoDefinitivoDaChamada>();
    }
}
