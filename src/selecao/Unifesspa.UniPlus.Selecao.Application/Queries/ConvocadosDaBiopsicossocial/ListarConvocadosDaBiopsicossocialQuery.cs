namespace Unifesspa.UniPlus.Selecao.Application.Queries.ConvocadosDaBiopsicossocial;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ConvocadosDaBiopsicossocial;
using Unifesspa.UniPlus.Selecao.Application.Services.ConvocadosDaBiopsicossocial;

/// <summary>Os filtros dos convocados, como foram pedidos; o que não vier não filtra.</summary>
public sealed record FiltrosDosConvocadosDaBiopsicossocial(string? Busca, string? TipoDeDeficiencia, string? Modalidade)
{
    // Dado protegido: não sai na impressão padrão.
    public override string ToString() => nameof(FiltrosDosConvocadosDaBiopsicossocial);
}

/// <summary>Uma página dos convocados de uma chamada para a avaliação biopsicossocial.</summary>
/// <param name="IncluirTotal">Se informa quantos são somando todas as páginas.</param>
public sealed record ListarConvocadosDaBiopsicossocialQuery(ChamadaDaBiopsicossocial Chamada, FiltrosDosConvocadosDaBiopsicossocial Filtros,
    PedidoDaPaginaEmMemoria Pagina, bool IncluirTotal) : IQuery<Result<PaginaDeConvocadosDaBiopsicossocial>>
{
    // Dado protegido: não sai na impressão padrão.
    public override string ToString() => nameof(ListarConvocadosDaBiopsicossocialQuery);
}

/// <param name="Total">Quantos são somando todas as páginas; nulo quando não foi pedido.</param>
public sealed record PaginaDeConvocadosDaBiopsicossocial(IReadOnlyList<ConvocadoDaBiopsicossocialDto> Itens,
    (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo, int? Total)
{
    // Dado protegido: não sai na impressão padrão.
    public override string ToString() => nameof(PaginaDeConvocadosDaBiopsicossocial);
}
