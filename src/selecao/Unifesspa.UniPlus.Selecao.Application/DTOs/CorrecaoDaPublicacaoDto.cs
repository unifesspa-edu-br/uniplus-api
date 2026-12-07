namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using System.ComponentModel;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A correção direta de uma publicação.</summary>
public sealed record CorrecaoDaPublicacaoDto(
    [property: Description("Identificador do ato que corrigiu diretamente esta publicação.")] Guid AtoId,
    [property: Description("Nome do tipo do ato que corrigiu a publicação.")] string TipoNome,
    [property: Description("Número do ato que corrigiu a publicação, quando declarado.")] string? Numero,
    [property: Description("Retificação quando a correção criou versão de configuração; errata nos demais casos.")] CodigoComRotulo<NaturezaDaCorrecao> Natureza);

/// <summary>A publicação que substituiu uma publicação em novo ciclo.</summary>
public sealed record SubstituicaoDaPublicacaoDto(
    [property: Description("Identificador do ato que substituiu esta publicação.")] Guid AtoId,
    [property: Description("Nome do tipo do ato que substituiu a publicação.")] string TipoNome,
    [property: Description("Número do ato que substituiu a publicação, quando declarado.")] string? Numero,
    [property: Description("Data do ato que substituiu esta publicação.")] DateOnly DataDoAto);
