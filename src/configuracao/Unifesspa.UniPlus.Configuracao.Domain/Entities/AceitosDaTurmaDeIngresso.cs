namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;

/// <summary>
/// Os campos de uma turma que as conferências de campo aceitaram; <see langword="null"/> é campo ausente ou recusado. As
/// conferências que olham as outras turmas da oferta só rodam com os campos de que dependem aceitos: com um deles recusado,
/// a recusa derivada de um valor inválido não diria nada além do que a recusa do campo já disse.
/// </summary>
internal sealed record AceitosDaTurmaDeIngresso(int? Numero, string? Nome, int? AnoDeIngresso, int? PeriodoDeIngresso, int? TotalDeVagas)
{
    /// <summary>A soma das vagas do ano depende só do ano e do total de vagas.</summary>
    public bool PermiteConferirASoma => AnoDeIngresso is not null && TotalDeVagas is not null;

    /// <summary>A unicidade do número depende do número e do ano.</summary>
    public bool PermiteConferirONumero => Numero is not null && AnoDeIngresso is not null;

    /// <summary>A unicidade do nome depende do nome, do ano e do período.</summary>
    public bool PermiteConferirONome => Nome is not null && AnoDeIngresso is not null && PeriodoDeIngresso is not null;
}
