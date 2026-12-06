namespace Unifesspa.UniPlus.Infrastructure.Core.Messaging;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;

using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

public static class ReentregaDoResultadoDaVerificacao
{
    public static void Configurar(HandlerChain chain)
    {
        ArgumentNullException.ThrowIfNull(chain);
        chain.OnException<ResultadoDaVerificacaoInvalidoException>().MoveToErrorQueue();
        chain.OnException<Exception>()
            .RetryWithCooldown(TimeSpan.FromMilliseconds(200), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5))
            .Then.MoveToErrorQueue();
    }
}
