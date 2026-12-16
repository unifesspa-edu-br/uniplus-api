namespace Unifesspa.UniPlus.Selecao.Application.Services.GradeDeInscricoes;

public sealed record GradeDeInscricoesDoProcesso(int? NumeroDeOpcoesDeCurso, IReadOnlyList<OfertaDaGrade> Ofertas);
