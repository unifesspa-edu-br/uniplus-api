namespace Unifesspa.UniPlus.Selecao.Application.Queries.IndicacaoDaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

/// <summary>Uma página das pessoas convocadas de uma análise, nas chamadas da fase.</summary>
/// <param name="IncluirTotal">Se informa quantas são somando todas as páginas.</param>
public sealed record ListarConvocacoesDaAnaliseQuery(
    FaseNaIndicacao Fase, FiltrosPedidosDasConvocacoes Filtros, PedidoDaPaginaEmMemoria Pagina, bool IncluirTotal)
    : IQuery<Result<PaginaDeConvocacoesDaAnalise>>
{
    // Dado protegido: não sai na impressão padrão.
    public override string ToString() => nameof(ListarConvocacoesDaAnaliseQuery);
}

/// <param name="Total">Quantas são somando todas as páginas; nulo quando não foi pedido.</param>
public sealed record PaginaDeConvocacoesDaAnalise(IReadOnlyList<ConvocacaoDaAnaliseDto> Itens, (string SortKey, Guid Id)? Anterior,
    (string SortKey, Guid Id)? Proximo, int? Total)
{
    // Dado protegido: não sai na impressão padrão.
    public override string ToString() => nameof(PaginaDeConvocacoesDaAnalise);
}
