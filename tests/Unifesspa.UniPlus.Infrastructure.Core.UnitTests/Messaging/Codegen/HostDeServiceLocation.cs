namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Messaging.Codegen;

using JasperFx.CodeGeneration;
using JasperFx.CodeGeneration.Model;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Wolverine;

internal static class HostDeServiceLocation
{
    public static IHostBuilder Criar(bool optIn, ServiceLocationPolicy politica = ServiceLocationPolicy.NotAllowed) =>
        Host.CreateDefaultBuilder()
            .ConfigureServices(services => services.AddScoped<IPortaDeTeste, ImplementacaoInterna>())
            .UseWolverine(opcoes => Configurar(opcoes, optIn, politica));

    private static void Configurar(WolverineOptions opcoes, bool optIn, ServiceLocationPolicy politica)
    {
        opcoes.Discovery.DisableConventionalDiscovery();
        opcoes.Discovery.IncludeType(typeof(HandlerDeServiceLocation));
        opcoes.CodeGeneration.TypeLoadMode = TypeLoadMode.Static;
        opcoes.ServiceLocationPolicy = politica;
        if (optIn)
        {
            opcoes.CodeGeneration.AlwaysUseServiceLocationFor<IPortaDeTeste>();
        }
    }
}

public interface IPortaDeTeste { string Obter(); }

internal sealed class ImplementacaoInterna : IPortaDeTeste
{
    public string Obter() => "ok";
}

public sealed record MensagemDeServiceLocation;

public static class HandlerDeServiceLocation
{
    public static string Handle(MensagemDeServiceLocation mensagem, IPortaDeTeste porta)
    {
        ArgumentNullException.ThrowIfNull(porta);
        return porta.Obter();
    }
}
