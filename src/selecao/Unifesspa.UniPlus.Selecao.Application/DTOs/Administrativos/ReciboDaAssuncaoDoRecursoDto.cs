namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

/// <summary>O recurso assumido por quem fez o pedido.</summary>
/// <param name="AtribuicaoId">A atribuição registrada.</param>
public sealed record ReciboDaAssuncaoDoRecursoDto(Guid AtribuicaoId);
