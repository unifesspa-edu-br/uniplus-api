namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using DTOs;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

/// <summary>Publica o resultado preliminar consolidado de uma chamada: o ato, o que sustenta cada resultado e o prazo de recurso.</summary>
/// <param name="ProcessoSeletivoId">O processo que publica o resultado.</param>
/// <param name="ChamadaId">A chamada cujo resultado se publica.</param>
/// <param name="ProdutoId">O <c>Id</c> do resultado na versão do edital que a chamada fixou.</param>
/// <param name="Numero">Número que o documento declara, quando o tipo o tem.</param>
/// <param name="DataDoAto">Data que o documento declara; não conta para prazo, vigência nem escolha do tipo de ato.</param>
/// <param name="DocumentoPrincipalId">O documento a publicar confirmado que é o principal, sempre PDF.</param>
/// <param name="PoliticaDeDivulgacaoConfirmada">
/// Se a pessoa confirmou que o PDF segue a política de divulgação da versão do edital que a chamada fixou.
/// </param>
/// <param name="DocumentoDoResultadoId">A lista do resultado gerada para a chamada; sem ela nada se publica.</param>
/// <param name="ArquivosAssinados">O PDF assinado de cada parte da lista, pelo último envio confirmado.</param>
public sealed record PublicarResultadoPreliminarDaChamadaCommand(
    Guid ProcessoSeletivoId,
    Guid ChamadaId,
    Guid ProdutoId,
    string? Numero,
    DateOnly? DataDoAto,
    Guid? DocumentoPrincipalId,
    bool PoliticaDeDivulgacaoConfirmada = false,
    Guid? DocumentoDoResultadoId = null,
    IReadOnlyList<ArquivoAssinadoDoAto>? ArquivosAssinados = null) : ICommand<Result<AtoPublicadoDto>>, IDadosDoResultadoDaChamada
{
    /// <summary>Os nomes de quem assina vêm da lista gerada, nunca do pedido.</summary>
    public string? Assinante => null;

    /// <summary>O pedido não informa quem assina.</summary>
    public bool AssinanteVemDoPedido => false;

    /// <summary>O pedido não traz anexos: os arquivos do ato vêm da lista do resultado.</summary>
    public IReadOnlyList<AnexoSolicitadoDoAto>? Anexos => [];

    /// <summary>O resultado da chamada nunca corrige outro ato: a correção é feita pela publicação do item.</summary>
    public Guid? AtoCorrigidoId => null;

    /// <summary>Sem ato corrigido, não há motivo de correção.</summary>
    public string? MotivoDaCorrecao => null;
}
