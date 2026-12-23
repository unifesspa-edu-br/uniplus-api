namespace Unifesspa.UniPlus.Ingresso.Application.DTOs.Administrativos;

/// <summary>Código e nome de uma modalidade, como o edital a publicou.</summary>
public sealed record ModalidadeDaPropostaDto(string Codigo, string Nome)
{
    // A modalidade de uma pessoa não pode chegar a log pela representação em texto do registro.
    public override string ToString() => nameof(ModalidadeDaPropostaDto);
}
