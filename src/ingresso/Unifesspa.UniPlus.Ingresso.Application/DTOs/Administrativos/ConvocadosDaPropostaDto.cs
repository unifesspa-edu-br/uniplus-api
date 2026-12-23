namespace Unifesspa.UniPlus.Ingresso.Application.DTOs.Administrativos;

/// <summary>Quem um curso da proposta convocaria, para conferir antes de publicar a chamada.</summary>
/// <param name="ResumoDaProposta">O resumo da lista inteira. Diferente do que a consulta dos totais trouxe, a lista mudou.</param>
/// <param name="Convocados">Os convocados do curso, pela ordem de classificação.</param>
public sealed record ConvocadosDaPropostaDto(string ResumoDaProposta, IReadOnlyList<ConvocadoDaPropostaDto> Convocados)
{
    public override string ToString() => nameof(ConvocadosDaPropostaDto);
}
