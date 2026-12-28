namespace Unifesspa.UniPlus.Selecao.API;

using JasperFx;
using JasperFx.CodeGeneration;

using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;
using Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;
using Unifesspa.UniPlus.Verificador.Contratos;

using Wolverine.Configuration;
using Wolverine.Runtime.Handlers;

using PoliticaCompartilhada = Unifesspa.UniPlus.Infrastructure.Core.Messaging.ReentregaDoResultadoDaVerificacao;

/// <summary>
/// Política de falha do consumo do resultado da verificação. Sem regra, a primeira exceção manda o resultado para
/// a fila morta. A falha provável é transiente (banco, deadlock, entregas concorrentes), e insistir resolve; o
/// resultado sem veredicto é defeito do contrato e vai direto para a fila morta. Vive aqui porque a Application
/// não depende do Wolverine além dos atributos.
/// </summary>
internal sealed class ReentregaDoResultadoDaVerificacao : IHandlerPolicy
{
    public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
    {
        ArgumentNullException.ThrowIfNull(chains);

        foreach (HandlerChain chain in chains.Where(EhCadeiaDoResultadoDaVerificacao))
        {
            PoliticaCompartilhada.Configurar(chain);
        }
    }

    // Há uma cadeia por handler; aplicar a política a outro handler alteraria a reentrega da Autorização.
    internal static bool EhCadeiaDoResultadoDaVerificacao(HandlerChain chain) =>
        chain.MessageType == typeof(ResultadoDaVerificacaoDeArquivo)
        && chain.Handlers.Any(h => h.HandlerType == typeof(RegistrarResultadoDaVerificacaoDoArquivoHandler)
            || h.HandlerType == typeof(RegistrarResultadoDaVerificacaoDoDocumentoAPublicarHandler)
            || h.HandlerType == typeof(RegistrarResultadoDaVerificacaoDoTermoHandler));
}
