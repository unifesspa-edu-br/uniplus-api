namespace Unifesspa.UniPlus.Infrastructure.Core.Messaging;

using JasperFx;
using JasperFx.CodeGeneration;

using Wolverine.Persistence;
using Wolverine.Persistence.Sagas;
using Wolverine.Runtime.Handlers;

public static class TransacaoPelaEntidadeDoModulo
{
    public static void Aplicar(HandlerChain chain, GenerationRules rules, IServiceContainer container, Type entidade)
    {
        ArgumentNullException.ThrowIfNull(entidade);
        if (!rules.TryFindPersistenceFrameProvider(container, entidade, out IPersistenceFrameProvider? provider))
            throw new InvalidOperationException($"Não há persistência do Wolverine para {entidade.Name}.");
        provider!.ApplyTransactionSupport(chain, container, entidade);
    }
}
