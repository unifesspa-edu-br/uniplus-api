namespace Unifesspa.UniPlus.Selecao.API;

using JasperFx;
using JasperFx.CodeGeneration;

using Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;

using Wolverine.Configuration;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

/// <summary>
/// Repete o encaminhamento que falhou, no próprio consumo e sem agendar mensagem, e depois o leva à fila de erros. As falhas
/// esperadas passam em segundos: banco indisponível por um momento ou linha ocupada por quem designa integrantes da banca.
/// </summary>
internal sealed class ReentregaDoEncaminhamentoAsBancas : IHandlerPolicy
{
    public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
    {
        ArgumentNullException.ThrowIfNull(chains);
        foreach (HandlerChain chain in chains.Where(static c => c.MessageType == typeof(EncaminharConvocacaoAsBancas)
            || c.MessageType == typeof(EncaminharRecursoSemBanca)))
        {
            chain.OnException<Exception>()
                .RetryWithCooldown(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15))
                .Then.MoveToErrorQueue();
        }
    }
}
