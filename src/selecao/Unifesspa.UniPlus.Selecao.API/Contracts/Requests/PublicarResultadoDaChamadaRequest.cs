namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using System.ComponentModel;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

/// <summary>
/// Corpo de <see cref="Controllers.ProdutosPrevistosDoProcessoController.PublicarResultadoDaChamada"/>: omite o processo, a chamada e o
/// resultado, que vêm da rota. Quem assina não é informado: os nomes são os gravados na lista gerada.
/// </summary>
/// <param name="DataDoAto">Data que o documento declara; não conta para prazo, vigência nem escolha do tipo de ato.</param>
/// <param name="DocumentoPrincipalId">O documento a publicar confirmado que é o principal, sempre PDF.</param>
/// <param name="DocumentoDoResultadoId">A lista do resultado gerada para a chamada, pronta e atual.</param>
/// <param name="ArquivosAssinados">O PDF assinado de cada parte da lista, pelo último envio confirmado.</param>
/// <param name="Numero">Número que o documento declara, quando o tipo o tem.</param>
/// <param name="PoliticaDeDivulgacaoConfirmada">
/// Confirma que o PDF segue a política de divulgação da versão do edital que a chamada fixou; o sistema não confere o conteúdo do PDF.
/// </param>
public sealed record PublicarResultadoDaChamadaRequest(
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    DateOnly? DataDoAto,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    Guid? DocumentoPrincipalId,
    [property: ObrigatorioNoContrato]
    [property: Description("Lista do resultado gerada para a chamada. Obrigatória; ausente ou nula é recusada (422).")]
    Guid? DocumentoDoResultadoId,
    [property: ObrigatorioNoContrato]
    [property: Description("O PDF assinado de cada parte da lista. Obrigatório; parte sem assinado é recusada (422).")]
    IReadOnlyList<ArquivoAssinadoDoAto>? ArquivosAssinados,
    string? Numero = null,
    bool PoliticaDeDivulgacaoConfirmada = false)
{
    internal PublicarResultadoPreliminarDaChamadaCommand ParaComando(Guid processoSeletivoId, Guid chamadaId, Guid produtoId) => new(
        processoSeletivoId, chamadaId, produtoId, Numero, DataDoAto, DocumentoPrincipalId, PoliticaDeDivulgacaoConfirmada,
        DocumentoDoResultadoId, ArquivosAssinados);
}
