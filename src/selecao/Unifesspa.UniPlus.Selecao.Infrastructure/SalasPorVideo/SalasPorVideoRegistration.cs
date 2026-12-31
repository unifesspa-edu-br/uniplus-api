namespace Unifesspa.UniPlus.Selecao.Infrastructure.SalasPorVideo;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;

internal static class SalasPorVideoRegistration
{
    public static void AddSalasPorVideo(this IServiceCollection services)
    {
        ClienteHttpDoGoogle.Registrar(services, AgendaDoGoogle.NomeDoCliente, new Uri("https://www.googleapis.com/calendar/v3/"));
        services.AddTransient<IAgendaDoGoogle, AgendaDoGoogle>();
    }
}
