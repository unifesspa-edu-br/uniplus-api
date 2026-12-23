namespace Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;

/// <summary>Os cálculos da classificação registrados para um item do edital, em páginas.</summary>
/// <param name="Item">O item em que o acesso foi decidido: a consulta lê a mesma versão publicada.</param>
public sealed record ListarCalculosDaClassificacaoQuery(Guid ProcessoSeletivoId, ItemDaClassificacao Item, PedidoDaPaginaEmMemoria Pagina, bool IncluirTotal) : IQuery<Result<PaginaDeCalculosDaClassificacao>>;

/// <param name="Total">Nulo quando não foi pedido.</param>
public sealed record PaginaDeCalculosDaClassificacao(IReadOnlyList<CalculoDaClassificacaoDoItemDto> Itens,
    (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo, int? Total);
