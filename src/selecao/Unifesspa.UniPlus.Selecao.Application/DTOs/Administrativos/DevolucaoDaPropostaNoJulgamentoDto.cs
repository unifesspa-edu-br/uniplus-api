namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

/// <summary>A devolução de uma proposta para que se registrasse outra, sem dizer quem a devolveu.</summary>
/// <param name="Justificativa">Por que a proposta foi devolvida.</param>
/// <param name="DevolvidaEm">Quando ela foi devolvida.</param>
public sealed record DevolucaoDaPropostaNoJulgamentoDto(string Justificativa, DateTimeOffset DevolvidaEm)
{
    public override string ToString() => nameof(DevolucaoDaPropostaNoJulgamentoDto);
}
