namespace Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Dados informados para uma turma de ingresso.</summary>
public sealed record DeclaracaoDaTurmaDeIngresso(
    [property: ObrigatorioNoContrato] int? Numero,
    [property: ObrigatorioNoContrato] string? Nome,
    [property: ObrigatorioNoContrato] int? AnoDeIngresso,
    [property: ObrigatorioNoContrato] int? PeriodoDeIngresso,
    [property: ObrigatorioNoContrato] int? TotalDeVagas,
    [property: ObrigatorioNoContrato] string? IdentificadorDoCurriculoNoSistemaAcademico);
