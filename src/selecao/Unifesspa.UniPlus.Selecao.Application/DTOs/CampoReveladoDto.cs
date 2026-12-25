namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

/// <summary>O valor completo de um campo identificador de uma inscrição, revelado a quem tem a permissão de revelar.</summary>
/// <param name="DadoCodigo">O código do dado revelado.</param>
/// <param name="Valor">O valor completo, como o candidato o informou.</param>
public sealed record CampoReveladoDto(string DadoCodigo, string Valor)
{
    // A impressão padrão do registro levaria o valor aos logs.
    public override string ToString() => nameof(CampoReveladoDto);
}
