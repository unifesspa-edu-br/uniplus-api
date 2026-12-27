namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

/// <summary>O prazo atual da manifestação de interesse de uma chamada, como a equipe o vê.</summary>
/// <param name="NumeroDaChamada">O número da chamada, a partir de 1.</param>
/// <param name="Inicio">Quando o prazo começa; o instante já faz parte do prazo.</param>
/// <param name="Fim">A data-limite; o instante ainda faz parte do prazo.</param>
/// <param name="DefinidoEm">Quando o prazo atual foi definido ou alterado pela última vez.</param>
public sealed record PrazoDaManifestacaoDto(int NumeroDaChamada, DateTimeOffset Inicio, DateTimeOffset Fim, DateTimeOffset DefinidoEm);
