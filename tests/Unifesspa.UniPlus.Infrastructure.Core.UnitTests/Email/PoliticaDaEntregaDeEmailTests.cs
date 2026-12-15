namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Email;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Email;

using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

public sealed class PoliticaDaEntregaDeEmailTests
{
    [Fact]
    public void Configure_FalhaTransitoria_LimiteCorrespondeAsTentativasDaPolitica()
    {
        HandlerChain cadeia = new(typeof(EntregarEmail), null!);
        EntregaDeEmail.Configure(cadeia);
        FailureRule regra = cadeia.Failures.Single(r => r.Match.Matches(new TimeoutException()));
        regra.Count().Should().Be(EntregaDeEmail.TentativasMaximasDaEntrega);
        regra.Last().Describe().Should().Be("Move to error queue");
    }
}
