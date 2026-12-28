namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

/// <summary>Uma página dos recursos que aguardam banca na fase.</summary>
public sealed record ListarRecursosSemBancaQuery(FaseComRecursosSemBanca Fase, PedidoDaPaginaEmMemoria Pagina, bool IncluirTotal)
    : IQuery<Result<PaginaDeRecursosSemBanca>>
{
    public override string ToString() => nameof(ListarRecursosSemBancaQuery);
}

/// <summary>Os recursos de uma página e as posições das páginas vizinhas.</summary>
public sealed record PaginaDeRecursosSemBanca(IReadOnlyList<RecursoSemBancaDto> Itens, (string SortKey, Guid Id)? Anterior,
    (string SortKey, Guid Id)? Proximo, int? Total)
{
    public override string ToString() => nameof(PaginaDeRecursosSemBanca);
}
