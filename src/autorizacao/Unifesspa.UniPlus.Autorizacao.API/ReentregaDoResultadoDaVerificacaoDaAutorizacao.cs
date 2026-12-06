namespace Unifesspa.UniPlus.Autorizacao.API;

using JasperFx;
using JasperFx.CodeGeneration;

using Unifesspa.UniPlus.Infrastructure.Core.Messaging;

using Wolverine.Configuration;
using Wolverine.Runtime.Handlers;

/// <summary>
/// Política de falha do consumo do resultado da verificação dos PDFs da Autorização. Sem regra, a primeira
/// exceção manda o resultado para a fila morta. A falha provável é transiente (banco, deadlock, entregas
/// concorrentes), e insistir resolve; o resultado sem veredicto é defeito do contrato e vai direto para a fila
/// morta. O mesmo tipo de mensagem tem uma cadeia por handler preso à fila; a política
/// vale só para a cadeia do handler da Autorização.
/// </summary>
internal sealed class ReentregaDoResultadoDaVerificacaoDaAutorizacao : IHandlerPolicy
{
    public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
    {
        ArgumentNullException.ThrowIfNull(chains);

        foreach (HandlerChain chain in chains.Where(CadeiaDoResultadoDaVerificacaoDaAutorizacao.Eh))
        {
            ReentregaDoResultadoDaVerificacao.Configurar(chain);
        }
    }
}
