namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>O que a banca pede ao listar as inscrições de um cálculo.</summary>
public sealed record PedidoDeConsulta(
    Guid ProcessoSeletivoId, AtoAutorizadoDaBanca Ato, Guid CalculoId, FiltroDosPareceres Filtro, PedidoDaPaginaEmMemoria Pagina);

/// <summary>O que a banca pede ao reler o parecer de uma inscrição.</summary>
public sealed record PedidoDeReleitura(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca Ato, Guid CalculoId, Guid InscricaoId);

/// <summary>Uma página da consulta.</summary>
public sealed record PaginaDaConsulta<TItem>(
    IReadOnlyList<TItem> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo, int Total);
