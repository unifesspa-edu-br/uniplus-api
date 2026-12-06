namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Messaging;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Messaging;
using Unifesspa.UniPlus.Verificador.Contratos;

using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

public sealed class ReentregaDoResultadoDaVerificacaoTests
{
    [Fact]
    public void Configurar_ResultadoInvalidoEDemaisFalhas_AplicaRegrasEmOrdem()
    {
        HandlerChain cadeia = new(typeof(ResultadoDaVerificacaoDeArquivo), null!);
        ReentregaDoResultadoDaVerificacao.Configurar(cadeia);
        FailureRule[] regras = [.. cadeia.Failures];
        regras.Should().HaveCount(2);
        regras[0].Match.Matches(new ResultadoDaVerificacaoInvalidoException()).Should().BeTrue();
        regras[0].Match.Matches(new TimeoutException()).Should().BeFalse();
        regras[1].Match.Matches(new TimeoutException()).Should().BeTrue();
        regras[0].Select(slot => slot.Describe()).Should().Equal("Move to error queue");
        regras[1].Select(slot => slot.Describe()).Should().Equal(
            "Retry inline with a delay of 00:00:00.2000000", "Retry inline with a delay of 00:00:01",
            "Retry inline with a delay of 00:00:05", "Move to error queue");
    }
}
