namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Mensageria;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Unifesspa.UniPlus.Selecao.API;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;

using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

public sealed class ReentregaDaGeracaoDoDocumentoDoResultadoTests
{
    [Fact(DisplayName = "A mensagem é repetida depois de 1 s, 5 s, 30 s e 2 min, vai à fila de erro e pode executar por cinco minutos além do prazo")]
    public async Task Apply_MensagemDaGeracao_RepeteELimitaOTempo()
    {
        using IHost host = Host.CreateDefaultBuilder().UseWolverine(static opcoes =>
        {
            opcoes.Discovery.DisableConventionalDiscovery().IncludeType(typeof(TratadorDaGeracaoDeTeste));
            opcoes.Policies.Add(new ReentregaDaGeracaoDoDocumentoDoResultado(TimeSpan.FromMinutes(60)));
        }).Build();
        await host.StartAsync();

        Conferir(host.Services.GetRequiredService<HandlerGraph>().ChainFor<GerarDocumentoDoResultado>()!);

        await host.StopAsync();
    }

    private static void Conferir(HandlerChain cadeia)
    {
        cadeia.ExecutionTimeoutInSeconds.Should().Be(65 * 60);
        FailureRule regra = cadeia.Failures.Should().ContainSingle().Subject;
        regra.Match.Matches(new InvalidOperationException()).Should().BeTrue();
        regra.Select(static acao => acao.Describe()).Should().Equal(
            "Retry inline with a delay of 00:00:01", "Retry inline with a delay of 00:00:05", "Retry inline with a delay of 00:00:30",
            "Retry inline with a delay of 00:02:00", "Move to error queue");
    }
}

public static class TratadorDaGeracaoDeTeste
{
    public static void Handle(GerarDocumentoDoResultado mensagem) => ArgumentNullException.ThrowIfNull(mensagem);
}
