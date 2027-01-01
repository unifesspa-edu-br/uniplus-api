namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

/// <summary>A falta que vale para a avaliação.</summary>
public sealed record FaltaVigente(Guid AvaliacaoId, Guid PresencaId, Guid? MotivoId)
{
    public override string ToString() => nameof(FaltaVigente);
}
