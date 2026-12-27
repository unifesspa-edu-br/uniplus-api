namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class ConferenciaDasNotasDaProposta
{
    internal static IEnumerable<FieldError> Recusas(TipoMotivoDeDecisao tipo, PedidoDeProposta pedido, ContextoDasNotasDaProposta contexto) =>
    [
        .. !EdicoesQueAceitamNota.TipoAceita(tipo) && pedido.Notas.Count > 0
            ? new[] { new FieldError("notas", JulgamentoDeRecursoErrors.PropostaNaoAceitaNota()) } : [],
        .. contexto.Impedimento is { } impedimento ? new[] { new FieldError("notas", impedimento) } : [],
        .. Conferir(pedido.Notas, contexto),
    ];

    private static IEnumerable<FieldError> Conferir(IReadOnlyList<NotaInformadaNaProposta> notas, ContextoDasNotasDaProposta contexto) =>
    [
        .. DeCadaNota(notas, n => EdicoesQueAceitamNota.Indicada(contexto, n.EdicaoCodigo),
            "edicaoCodigo", JulgamentoDeRecursoErrors.NotaDeEdicaoNaoIndicada),
        .. DeCadaNota(notas, AreaValida, "areaCodigo", JulgamentoDeRecursoErrors.NotaDeAreaInvalida),
        .. DeCadaNota(notas, ValorValido, "nota", JulgamentoDeRecursoErrors.NotaInvalida),
        .. DeCadaNota(notas, SituacaoValida, "situacao", JulgamentoDeRecursoErrors.NotaComSituacaoInvalida),
        .. DeCadaNota(notas, n => !ValorValido(n) || !SituacaoValida(n) || NotaDaProposta.NotaCompativelComSituacao(n.Nota, n.Situacao), "nota", JulgamentoDeRecursoErrors.NotaDeProvaAusente),
        .. Repetidas(notas),
        .. contexto.Impedimento is null ? EdicoesSemAvaliacao(notas, contexto) : [],
        .. contexto.Impedimento is null ? EdicoesEliminadas(notas, contexto) : [],
    ];

    private static IEnumerable<FieldError> DeCadaNota(IReadOnlyList<NotaInformadaNaProposta> notas,
        Func<NotaInformadaNaProposta, bool> aceita, string campo, Func<DomainError> erro) =>
        notas.Select((nota, posicao) => (nota, posicao)).Where(item => !aceita(item.nota))
            .Select(item => new FieldError($"notas[{item.posicao}].{campo}", erro()));

    private static bool AreaValida(NotaInformadaNaProposta nota) => NotaDaProposta.AreaValida(nota.AreaCodigo);
    private static bool ValorValido(NotaInformadaNaProposta nota) => NotaDaProposta.ValorValido(nota.Nota);
    private static bool SituacaoValida(NotaInformadaNaProposta nota) => NotaDaProposta.SituacaoValida(nota.Situacao);

    private static IEnumerable<FieldError> Repetidas(IReadOnlyList<NotaInformadaNaProposta> notas)
    {
        HashSet<(string?, string?)> vistas = [];
        for (int i = 0; i < notas.Count; i++)
        {
            NotaInformadaNaProposta nota = notas[i];
            if (nota.EdicaoCodigo is not null && AreaValida(nota) && !vistas.Add((nota.EdicaoCodigo, nota.AreaCodigo)))
                yield return new($"notas[{i}]", JulgamentoDeRecursoErrors.NotaRepetida());
        }
    }

    private static IEnumerable<FieldError> EdicoesSemAvaliacao(IReadOnlyList<NotaInformadaNaProposta> notas, ContextoDasNotasDaProposta contexto) =>
        contexto.Avaliacoes.Where(a => EdicoesQueAceitamNota.ExigeCincoAreas(a) && notas.Any(n => n.EdicaoCodigo == a.Edicao.Codigo))
            .Where(a => notas.Where(n => n.EdicaoCodigo == a.Edicao.Codigo && AreaValida(n)).Select(n => n.AreaCodigo).Distinct().Count() != AreaDoEnem.Todas.Count)
            .Select(_ => new FieldError("notas", JulgamentoDeRecursoErrors.AvaliacaoSemCincoAreas()));

    private static IEnumerable<FieldError> EdicoesEliminadas(IReadOnlyList<NotaInformadaNaProposta> notas, ContextoDasNotasDaProposta contexto) =>
        contexto.Avaliacoes.GroupBy(a => a.Edicao.Codigo)
            .Where(grupo => EdicoesQueAceitamNota.Eliminada(contexto, grupo.Key) && notas.Any(n => n.EdicaoCodigo == grupo.Key))
            .Select(_ => new FieldError("notas", JulgamentoDeRecursoErrors.LinhasEliminadasNoCurso()));
}
