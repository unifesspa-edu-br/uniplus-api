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
/// <param name="Assinante">Quem assina o ato; ausente, a forma do pedido o recusa.</param>
/// <param name="DocumentoPrincipalId">O documento a publicar confirmado que é o principal, sempre PDF.</param>
/// <param name="PoliticaDeDivulgacaoConfirmada">
/// Se a pessoa confirmou que o PDF segue a política de divulgação da versão do edital que a chamada fixou.
/// </param>
public sealed record PublicarResultadoPreliminarDaChamadaCommand(
    Guid ProcessoSeletivoId,
    Guid ChamadaId,
    Guid ProdutoId,
    string? Numero,
    DateOnly? DataDoAto,
    string? Assinante,
    Guid? DocumentoPrincipalId,
    bool PoliticaDeDivulgacaoConfirmada = false) : ICommand<Result<AtoPublicadoDto>>, IDadosDoResultadoDaChamada
{
    /// <summary>O resultado da chamada sai sem anexos.</summary>
    public IReadOnlyList<AnexoSolicitadoDoAto>? Anexos => [];

    /// <summary>O resultado da chamada nunca corrige outro ato: a correção é feita pela publicação do item.</summary>
    public Guid? AtoCorrigidoId => null;

    /// <summary>Sem ato corrigido, não há motivo de correção.</summary>
    public string? MotivoDaCorrecao => null;
}
