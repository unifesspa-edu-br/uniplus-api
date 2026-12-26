namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>O que o registro da banca sobre a pessoa permite ao marcá-la de novo. Os valores crescem com a restrição.</summary>
public enum SituacaoParaRemarcar
{
    /// <summary>Não há presença nem falta que valha.</summary>
    Livre = 0,

    /// <summary>Há presença, sem voto nem parecer: a remarcação pede o motivo.</summary>
    ExigeMotivo = 1,

    /// <summary>Há falta, ou presença de quem a banca já analisou.</summary>
    Impedida = 2,
}

/// <summary>A presença ou a falta que vale em uma participação, com o que a banca já analisou da pessoa.</summary>
public sealed record RegistroDaBancaNaParticipacao(
    Guid ParticipacaoId, SituacaoDaPresenca Presenca, bool TemVotoVigente, bool TemParecerVigente)
{
    /// <summary>A participação sem registro que valha é livre e não chega a este tipo.</summary>
    public SituacaoParaRemarcar ParaRemarcar =>
        Presenca == SituacaoDaPresenca.Presente && !TemVotoVigente && !TemParecerVigente
            ? SituacaoParaRemarcar.ExigeMotivo
            : SituacaoParaRemarcar.Impedida;

    /// <summary>A situação de um grupo de pessoas, como a sessão inteira; sem nenhum registro, é livre.</summary>
    public static SituacaoParaRemarcar MaisRestritiva(IEnumerable<RegistroDaBancaNaParticipacao> registros) =>
        registros.Select(static registro => registro.ParaRemarcar).DefaultIfEmpty(SituacaoParaRemarcar.Livre).Max();

    public override string ToString() => nameof(RegistroDaBancaNaParticipacao);
}
