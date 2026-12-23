namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Collections.Concurrent;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Unifesspa.UniPlus.Selecao.API;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;

using Wolverine;
using Wolverine.Configuration;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;
using Wolverine.Tracking;

public sealed class ReentregaDoCalculoDaClassificacaoTests
{
    [Fact(DisplayName = "A execução tem metade do prazo da tela, e o estouro é repetido uma vez antes das demais falhas três")]
    public void Apply_DefineOPrazoEAsRegrasEmOrdem()
    {
        HandlerChain cadeia = new(typeof(ImportacaoDasNotasConfirmada), null!);

        new ReentregaDoCalculoDaClassificacao().Apply([cadeia], null!, null!);

        cadeia.ExecutionTimeoutInSeconds.Should().Be(150);
        FailureRule[] regras = [.. cadeia.Failures];
        regras.Should().HaveCount(2);
        regras[0].Match.Matches(new TaskCanceledException()).Should().BeTrue();
        regras[0].Match.Matches(new InvalidOperationException()).Should().BeFalse();
        regras[1].Match.Matches(new InvalidOperationException()).Should().BeTrue();
        regras[0].Select(static acao => acao.Describe()).Should().HaveCount(2).And.HaveElementAt(1, "Move to error queue");
        regras[1].Select(static acao => acao.Describe()).Should().HaveCount(4);
    }

    [Fact(DisplayName = "A execução que estoura o tempo é tentada duas vezes, e não as quatro da regra geral")]
    public async Task Apply_EstouroDoTempo_TentaDuasVezes()
    {
        TentativasDoCalculoDeTeste tentativas = new();
        using IHost host = CriarHost(tentativas);
        await host.StartAsync();

        await host.TrackActivity().Timeout(TimeSpan.FromSeconds(30)).DoNotAssertOnExceptionsDetected()
            .SendMessageAndWaitAsync(new ImportacaoDasNotasConfirmada(Guid.CreateVersion7(), Guid.CreateVersion7()));
        await host.StopAsync();

        tentativas.Excecoes.Should().HaveCount(2).And.AllBeAssignableTo<OperationCanceledException>();
    }

    private static IHost CriarHost(TentativasDoCalculoDeTeste tentativas) => Host.CreateDefaultBuilder()
        .ConfigureServices(servicos => servicos.AddSingleton(tentativas))
        .UseWolverine(static opcoes =>
        {
            opcoes.Discovery.DisableConventionalDiscovery().IncludeType(typeof(CalculoQueNaoTerminaDeTeste));
            opcoes.Policies.Add<ReentregaDoCalculoDaClassificacao>();
            opcoes.Policies.Add<PrazoCurtoDeTeste>();
        }).Build();
}

public sealed class TentativasDoCalculoDeTeste
{
    public ConcurrentQueue<Exception> Excecoes { get; } = new();
}

/// <summary>Espera até o tempo de execução acabar, como uma consulta ao banco que recebe o cancelamento.</summary>
public static class CalculoQueNaoTerminaDeTeste
{
    public static async Task Handle(
        ImportacaoDasNotasConfirmada mensagem, TentativasDoCalculoDeTeste tentativas, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mensagem);
        ArgumentNullException.ThrowIfNull(tentativas);
        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        }
        catch (OperationCanceledException excecao)
        {
            tentativas.Excecoes.Enqueue(excecao);
            throw;
        }
    }
}

/// <summary>Troca os 150 segundos por um, depois de a política do cálculo ser aplicada.</summary>
internal sealed class PrazoCurtoDeTeste : IHandlerPolicy
{
    public void Apply(IReadOnlyList<HandlerChain> chains, JasperFx.CodeGeneration.GenerationRules rules, JasperFx.IServiceContainer container)
    {
        foreach (HandlerChain chain in chains) chain.ExecutionTimeoutInSeconds = 1;
    }
}
