namespace Unifesspa.UniPlus.Selecao.API;

using JasperFx;
using JasperFx.CodeGeneration;

using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;

using Wolverine.Configuration;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

/// <summary>Quanto tempo a mensagem que gera o documento do resultado pode executar e o que acontece quando ela falha.</summary>
/// <remarks>
/// Só chegam aqui a falha passageira do banco, como o reinício dele, e o cancelamento; as demais ficam gravadas no documento. A repetição gera
/// os arquivos de novo, e por isso as esperas dão tempo de o banco voltar. A regra vive aqui porque o handler está em Application, onde a
/// arquitetura proíbe depender do Wolverine além dos atributos.
/// </remarks>
/// <param name="prazoMaximo">O prazo da geração, que ela mesma controla e registra quando vence.</param>
internal sealed class ReentregaDaGeracaoDoDocumentoDoResultado(TimeSpan prazoMaximo) : IHandlerPolicy
{
    /// <summary>O tempo além do prazo, para a geração registrar que ele venceu antes de o Wolverine interromper a mensagem.</summary>
    internal static readonly TimeSpan Folga = TimeSpan.FromMinutes(5);

    /// <summary>A espera depois de cada falha; a que vem depois da última leva a mensagem à fila de erro.</summary>
    internal static readonly TimeSpan[] Esperas =
        [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(2)];

    public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
    {
        ArgumentNullException.ThrowIfNull(chains);

        foreach (HandlerChain chain in chains.Where(static c => c.MessageType == typeof(GerarDocumentoDoResultado)))
        {
            chain.ExecutionTimeoutInSeconds = (int)(prazoMaximo + Folga).TotalSeconds;
            chain.OnException<Exception>().RetryWithCooldown(Esperas).Then.MoveToErrorQueue();
        }
    }
}
