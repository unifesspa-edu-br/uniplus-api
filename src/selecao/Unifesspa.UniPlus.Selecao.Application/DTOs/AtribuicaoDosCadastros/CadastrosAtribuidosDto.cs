namespace Unifesspa.UniPlus.Selecao.Application.DTOs.AtribuicaoDosCadastros;

/// <summary>Os cadastros que passaram à pessoa escolhida, na ordem do pedido, e o instante, que é o mesmo para todos.</summary>
public sealed record CadastrosAtribuidosDto(DateTimeOffset AtribuidaEm, IReadOnlyList<CadastroAtribuidoDto> Atribuicoes);

/// <summary>Um cadastro atribuído e o registro da atribuição.</summary>
public sealed record CadastroAtribuidoDto(Guid AvaliacaoId, Guid AtribuicaoId);
