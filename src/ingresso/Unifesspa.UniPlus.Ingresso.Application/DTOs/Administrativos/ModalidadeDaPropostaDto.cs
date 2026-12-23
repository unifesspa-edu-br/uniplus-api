namespace Unifesspa.UniPlus.Ingresso.Application.DTOs.Administrativos;

/// <summary>Código e nome de uma modalidade, como o edital a publicou.</summary>
public sealed record ModalidadeDaPropostaDto(string Codigo, string Nome)
{
    // Ao lado de uma pessoa, a modalidade é dado sensível.
    public override string ToString() => nameof(ModalidadeDaPropostaDto);
}
