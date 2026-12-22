namespace Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>As inscrições que impedem o cálculo da classificação por uma causa, em páginas.</summary>
/// <param name="Item">O item em que o acesso foi decidido: a consulta lê a mesma versão publicada.</param>
public sealed record ListarPendenciasDoCalculoQuery(
    Guid ProcessoSeletivoId, ItemDaClassificacao Item, CausaDaPendenciaDoCalculo Causa, PedidoDaPaginaEmMemoria Pagina)
    : IQuery<Result<PaginaDePendenciasDoCalculo>>;

public sealed record PaginaDePendenciasDoCalculo(IReadOnlyList<PendenciaDaInscricaoNoCalculoDto> Itens,
    (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo, int Total);
