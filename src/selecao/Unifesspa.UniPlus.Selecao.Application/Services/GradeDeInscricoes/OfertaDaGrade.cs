namespace Unifesspa.UniPlus.Selecao.Application.Services.GradeDeInscricoes;

using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;

public sealed record OfertaDaGrade(
    Guid OfertaCursoOrigemId,
    CopiaDaOfertaDeCurso Copia,
    int TotalDeVagas,
    IReadOnlyList<ModalidadeDaGrade> Modalidades);
