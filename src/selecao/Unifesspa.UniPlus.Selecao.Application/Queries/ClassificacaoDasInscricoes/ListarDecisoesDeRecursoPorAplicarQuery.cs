namespace Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;

/// <summary>Decisões de recurso sobre nota ainda não processadas.</summary>
public sealed record ListarDecisoesDeRecursoPorAplicarQuery(Guid ProcessoSeletivoId, ItemDaClassificacao Item, PedidoDaPaginaEmMemoria Pagina)
    : IQuery<Result<PaginaDeDecisoesDeRecursoPorAplicar>>;

/// <summary>Página de decisões de recurso sobre nota.</summary>
public sealed record PaginaDeDecisoesDeRecursoPorAplicar(IReadOnlyList<DecisaoDeRecursoPorAplicarDto> Itens,
    (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo);
