namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>
/// A resposta do sistema acadêmico sobre o vínculo ativo de graduação do titular de uma inscrição, para uma chamada. Não leva o
/// CPF, o curso nem a matrícula.
/// </summary>
public sealed class ConsultaDeVinculoRecord
{
    public Guid InscricaoId { get; set; }

    public string FaseChave { get; set; } = string.Empty;

    public int NumeroDaChamada { get; set; }

    public bool PossuiVinculo { get; set; }

    public DateTimeOffset ConsultadaEm { get; set; }
}
