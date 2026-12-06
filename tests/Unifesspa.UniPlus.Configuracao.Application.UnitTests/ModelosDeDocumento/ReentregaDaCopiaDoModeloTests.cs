namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.ModelosDeDocumento;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Unifesspa.UniPlus.Configuracao.API;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento.Eventos;

using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

public sealed class ReentregaDaCopiaDoModeloTests
{
    [Fact]
    public async Task Apply_EventosDaCopia_ReagendaTresVezesEEnviaParaFilaMorta()
    {
        using IHost host = Host.CreateDefaultBuilder().UseWolverine(opcoes =>
        {
            opcoes.Discovery.IncludeType(typeof(TratadorDeEventosDaCopiaDeTeste));
            opcoes.Policies.Add<ReentregaDaCopiaDoModelo>();
        }).Build();
        await host.StartAsync();
        HandlerGraph grafo = host.Services.GetRequiredService<HandlerGraph>();
        Conferir(grafo.ChainFor<ModeloDeDocumentoAtivadoEvent>()!);
        Conferir(grafo.ChainFor<ArquivoDoModeloConfirmadoEvent>()!);
        await host.StopAsync();
    }

    private static void Conferir(HandlerChain cadeia)
    {
        FailureRule regra = cadeia.Failures.Should().ContainSingle().Subject;
        regra.Match.Matches(new InvalidOperationException()).Should().BeTrue();
        regra.Select(acao => acao.Describe()).Should().Equal(
            "Schedule Retry in 60 seconds", "Schedule Retry in 300 seconds",
            "Schedule Retry in 900 seconds", "Move to error queue");
    }
}

public static class TratadorDeEventosDaCopiaDeTeste
{
    public static void Handle(ModeloDeDocumentoAtivadoEvent evento) => ArgumentNullException.ThrowIfNull(evento);
    public static void Handle(ArquivoDoModeloConfirmadoEvent evento) => ArgumentNullException.ThrowIfNull(evento);
}
