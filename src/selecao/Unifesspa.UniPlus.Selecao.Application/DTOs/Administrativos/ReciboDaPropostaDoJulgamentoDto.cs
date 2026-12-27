namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

/// <summary>A proposta registrada no julgamento.</summary>
/// <param name="Id">A proposta, informada para votar nela.</param>
/// <param name="Melhora">Se a proposta melhora o que a pessoa contestou.</param>
public sealed record ReciboDaPropostaDoJulgamentoDto(Guid Id, bool Melhora);
