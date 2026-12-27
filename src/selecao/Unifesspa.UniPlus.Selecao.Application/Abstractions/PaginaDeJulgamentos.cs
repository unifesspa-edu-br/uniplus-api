namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>O que a lista de julgamentos da banca mostra.</summary>
/// <param name="Situacao">A situação escolhida; nula quando a lista não é filtrada.</param>
/// <param name="InstanteSeForAPrimeiraPagina">
/// O instante em que a situação é calculada quando a consulta não continua outra; a que continua mantém o da primeira.
/// </param>
public sealed record FiltroDaListaDeJulgamentos(SituacaoDoJulgamento? Situacao, DateTimeOffset InstanteSeForAPrimeiraPagina)
{
    /// <summary>
    /// Quando informado, só estes entram na página e no total: os julgamentos já conferidos que a banca pode julgar. O que
    /// chegar à banca depois da conferência fica para a consulta seguinte.
    /// </summary>
    public IReadOnlyCollection<Guid>? SoEstes { get; init; }
}

/// <summary>Uma página da lista de julgamentos da banca.</summary>
/// <param name="Total">Quantos julgamentos o filtro alcança; nulo quando o total não foi pedido.</param>
/// <param name="Instante">O instante em que a situação é calculada em todas as páginas da consulta.</param>
public sealed record PaginaDeJulgamentos(
    IReadOnlyList<JulgamentoDeRecurso> Itens,
    (string SortKey, Guid Id)? Anterior,
    (string SortKey, Guid Id)? Proximo,
    int? Total,
    DateTimeOffset Instante);
