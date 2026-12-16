namespace Unifesspa.UniPlus.Selecao.Application.Services.GradeDeInscricoes;

internal static class CandidatosPorVaga
{
    internal static decimal? De(long inscricoes, int vagas) =>
        vagas <= 0 ? null : Math.Round((decimal)inscricoes / vagas, 2, MidpointRounding.ToEven);
}
