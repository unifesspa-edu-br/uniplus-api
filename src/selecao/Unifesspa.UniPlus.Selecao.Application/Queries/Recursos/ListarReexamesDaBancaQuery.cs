namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Os recursos que a banca tem a reexaminar.</summary>
public sealed record ListarReexamesDaBancaQuery(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado, PaginaPedida Pagina)
    : IQuery<Result<ListaDeReexamesDaBanca>>;

public sealed record ListaDeReexamesDaBanca(IReadOnlyList<ReexameNaListaDto> Itens, (string SortKey, Guid Id)? Anterior,
    (string SortKey, Guid Id)? Proximo, int? Total);
