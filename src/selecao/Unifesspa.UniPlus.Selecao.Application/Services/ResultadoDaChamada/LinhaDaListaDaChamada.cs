namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
using Unifesspa.UniPlus.Regras.Enums;

internal enum SituacaoDaAnaliseNaLista
{
    Deferida,
    Indeferida,
    SemAvaliacao,
}

internal sealed record MotivoNaLista(string Descricao, IReadOnlyList<string> ItensDoEdital)
{
    public override string ToString() => nameof(MotivoNaLista);
}

internal sealed record AnaliseNaLista(TipoDeBanca Banca, SituacaoDaAnaliseNaLista Situacao, IReadOnlyList<MotivoNaLista> Motivos)
{
    public override string ToString() => nameof(AnaliseNaLista);
}

internal sealed record LinhaDaListaDaChamada(
    string NumeroDaInscricao, Guid InscricaoId, Guid OfertaCursoOrigemId, CopiaDaOfertaDeCurso Curso, IReadOnlyList<AnaliseNaLista> Analises)
{
    public override string ToString() => nameof(LinhaDaListaDaChamada);
}
