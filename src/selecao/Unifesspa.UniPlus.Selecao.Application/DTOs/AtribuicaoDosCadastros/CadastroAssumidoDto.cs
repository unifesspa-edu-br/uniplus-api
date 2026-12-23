namespace Unifesspa.UniPlus.Selecao.Application.DTOs.AtribuicaoDosCadastros;

/// <summary>O cadastro que passou a quem o assumiu.</summary>
public sealed record CadastroAssumidoDto(Guid AvaliacaoId, Guid AtribuicaoId, DateTimeOffset AtribuidaEm);
