namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>O registro que vale para uma pessoa da sessão, sem a justificativa nem quem o fez.</summary>
/// <param name="ParticipacaoId">A participação da pessoa.</param>
/// <param name="Situacao">Se ela compareceu.</param>
/// <param name="MotivoId">O motivo da falta; nulo na presença.</param>
/// <param name="RegistradaEm">Quando o registro foi feito.</param>
/// <param name="Corrigida">Se o registro corrigiu outro.</param>
public sealed record PresencaNaAgenda(
    Guid ParticipacaoId, SituacaoDaPresenca Situacao, Guid? MotivoId, DateTimeOffset RegistradaEm, bool Corrigida)
{
    // A situação é dado protegido: a impressão padrão do registro a levaria aos logs.
    public override string ToString() => nameof(PresencaNaAgenda);
}
