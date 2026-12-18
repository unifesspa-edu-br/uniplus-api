namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;


public sealed record AlternativaDaApuracaoDto(
    int Posicao,
    IReadOnlyList<CondicaoDaApuracaoDto> Condicoes);
