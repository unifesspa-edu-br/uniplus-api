namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Eliminacao;

using Enums;

using Services;

using Unifesspa.UniPlus.Regras.Services;

using ValueObjects;

internal static class EliminacoesNasAreasDoEnem
{
    internal static bool Corte(ParametrosEliminacaoPorCorteEmAreaDoEnem parametros, AvaliacaoParaEliminacao avaliacao) =>
        avaliacao.Areas.Any(area => area.AreaCodigo == parametros.AreaCodigo && area.Nota < parametros.Minimo);

    internal static bool Zero(ParametrosEliminacaoPorZeroEmAreaDoEnem parametros, AvaliacaoParaEliminacao avaliacao) =>
        avaliacao.Areas.Any(area => AreaDoEnem.Todas.Contains(area.AreaCodigo) && area.Nota == 0 && area.Situacao == SituacaoDaProvaNoEnem.Presente);

    internal static bool Falta(ParametrosEliminacaoPorFaltaEmDiaDeProvaDoEnem parametros, AvaliacaoParaEliminacao avaliacao) =>
        avaliacao.RetornoDoInep?.Forma == FormaDaEvidenciaDoInep.SemResultado ||
        avaliacao.Areas.Any(area => AreaDoEnem.Todas.Contains(area.AreaCodigo) && area.Situacao == SituacaoDaProvaNoEnem.Ausente);
}
