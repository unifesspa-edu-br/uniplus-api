namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

public sealed class ConsultaDosRecursosSemBanca(IJulgamentosDeRecurso julgamentos, IPaginadorEmMemoria paginador,
    SituacaoDosRecursosSemBanca situacao, AcessoDosRecursosExibidos acesso, DadosDosRecursosExibidos dados,
    InicioDosJulgamentos inicios, TimeProvider relogio)
{
    internal async Task<Result<PaginaDeRecursosSemBanca>> ListarAsync(
        ListarRecursosSemBancaQuery query, CancellationToken cancellationToken)
    {
        IReadOnlyList<RecursoQueAguardaBanca> recursos = await julgamentos.ListarQueAguardamBancaAsync(
            query.Fase.ProcessoSeletivoId, [.. query.Fase.Lugares.Select(static lugar => lugar.Lugar)], cancellationToken).ConfigureAwait(false);
        IReadOnlyList<RecursoQueAguardaBanca> restantes = await SemReexamePendenteAsync(
            query.Fase.ProcessoSeletivoId, recursos, cancellationToken).ConfigureAwait(false);
        PaginaEmMemoria<RecursoQueAguardaBanca> pagina = paginador.Paginar(
            [.. restantes.OrderBy(static recurso => recurso.IdDaLinha)], query.Pagina,
            [query.Fase.ProcessoSeletivoId.ToString("D"), query.Fase.FaseId.ToString("D")]);
        if (pagina.Itens.Count == 0) return Sucesso(query, pagina, []);
        // O registro vem antes de ler quem avaliou, o número e o nome. Quem deixar de aguardar depois dele sai da resposta.
        Result registro = await acesso.RegistrarAsync(query.Fase, pagina.Itens, cancellationToken).ConfigureAwait(false);
        if (registro.IsFailure) return Result<PaginaDeRecursosSemBanca>.Failure(registro.Error!);
        IReadOnlyList<RecursoComSituacao> lidos = await situacao.LerAsync(
            query.Fase.ProcessoSeletivoId, pagina.Itens, cancellationToken).ConfigureAwait(false);
        return Sucesso(query, pagina, await dados.LerAsync(query.Fase, lidos, cancellationToken).ConfigureAwait(false));
    }

    private async Task<IReadOnlyList<RecursoQueAguardaBanca>> SemReexamePendenteAsync(
        Guid processo, IReadOnlyList<RecursoQueAguardaBanca> recursos, CancellationToken cancellationToken)
    {
        if (recursos.Count == 0) return [];
        DateTimeOffset instante = relogio.GetUtcNow();
        IReadOnlyList<JulgamentoDeRecurso> lidos = await julgamentos.ListarParaEncaminharAsync(
            processo, [.. recursos.Select(static recurso => recurso.JulgamentoId)], cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, InicioDoJulgamento> iniciosLidos = await inicios
            .ListarAsync(lidos, instante, cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, JulgamentoDeRecurso> porId = lidos.ToDictionary(static julgamento => julgamento.Id);
        return [.. recursos.Where(recurso => porId.TryGetValue(recurso.JulgamentoId, out JulgamentoDeRecurso? julgamento)
            && !julgamento.AguardaReexameEm(iniciosLidos[julgamento.Id], instante))];
    }

    private static Result<PaginaDeRecursosSemBanca> Sucesso(ListarRecursosSemBancaQuery query,
        PaginaEmMemoria<RecursoQueAguardaBanca> pagina, RecursoSemBancaDto[] itens) =>
        Result<PaginaDeRecursosSemBanca>.Success(new(itens, pagina.Anterior, pagina.Proximo, query.IncluirTotal ? pagina.Total : null));
}
