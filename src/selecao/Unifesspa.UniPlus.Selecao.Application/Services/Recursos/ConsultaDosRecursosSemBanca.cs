namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

public sealed class ConsultaDosRecursosSemBanca(IJulgamentosDeRecurso julgamentos, IPaginadorEmMemoria paginador,
    SituacaoDosRecursosSemBanca situacao, AcessoDosRecursosExibidos acesso, DadosDosRecursosExibidos dados)
{
    internal async Task<Result<PaginaDeRecursosSemBanca>> ListarAsync(
        ListarRecursosSemBancaQuery query, CancellationToken cancellationToken)
    {
        IReadOnlyList<RecursoQueAguardaBanca> recursos = await julgamentos.ListarQueAguardamBancaAsync(
            query.Fase.ProcessoSeletivoId, [.. query.Fase.Lugares.Select(static lugar => lugar.Lugar)], cancellationToken).ConfigureAwait(false);
        PaginaEmMemoria<RecursoQueAguardaBanca> pagina = paginador.Paginar(
            [.. recursos.OrderBy(static recurso => recurso.IdDaLinha)], query.Pagina,
            [query.Fase.ProcessoSeletivoId.ToString("D"), query.Fase.FaseId.ToString("D")]);
        if (pagina.Itens.Count == 0) return Sucesso(query, pagina, []);
        // O registro vem antes de ler quem avaliou, o número e o nome. Quem deixar de aguardar depois dele sai da resposta.
        Result registro = await acesso.RegistrarAsync(query.Fase, pagina.Itens, cancellationToken).ConfigureAwait(false);
        if (registro.IsFailure) return Result<PaginaDeRecursosSemBanca>.Failure(registro.Error!);
        IReadOnlyList<RecursoComSituacao> lidos = await situacao.LerAsync(
            query.Fase.ProcessoSeletivoId, pagina.Itens, cancellationToken).ConfigureAwait(false);
        return Sucesso(query, pagina, await dados.LerAsync(query.Fase, lidos, cancellationToken).ConfigureAwait(false));
    }

    private static Result<PaginaDeRecursosSemBanca> Sucesso(ListarRecursosSemBancaQuery query,
        PaginaEmMemoria<RecursoQueAguardaBanca> pagina, RecursoSemBancaDto[] itens) =>
        Result<PaginaDeRecursosSemBanca>.Success(new(itens, pagina.Anterior, pagina.Proximo, query.IncluirTotal ? pagina.Total : null));
}
