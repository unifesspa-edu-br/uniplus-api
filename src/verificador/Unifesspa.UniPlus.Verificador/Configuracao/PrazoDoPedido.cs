namespace Unifesspa.UniPlus.Verificador.Configuracao;

using JasperFx;
using JasperFx.CodeGeneration;

using Unifesspa.UniPlus.Verificador.Contratos;

using Wolverine.Configuration;
using Wolverine.Runtime.Handlers;

/// <summary>
/// Dá ao pedido de verificação o prazo de <see cref="ConfiguracaoDoWolverine.PrazoDoPedidoDeVerificacao"/> no lugar do
/// padrão do Wolverine.
/// </summary>
internal sealed class PrazoDoPedido : IHandlerPolicy
{
    public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
    {
        ArgumentNullException.ThrowIfNull(chains);
        foreach (HandlerChain chain in chains.Where(static c => c.MessageType == typeof(PedidoDeVerificacaoDeArquivo)))
        {
            chain.ExecutionTimeoutInSeconds = (int)ConfiguracaoDoWolverine.PrazoDoPedidoDeVerificacao.TotalSeconds;
        }
    }
}
