namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>A lista de conferência que vale para uma análise.</summary>
/// <param name="Origem">Se a lista foi escolhida pela unidade ou é a que o edital declara.</param>
/// <param name="Itens">O que a banca confere, na ordem da lista.</param>
public sealed record ListaDeConferenciaDaAnaliseDto(
    CodigoComRotulo<OrigemDaListaDeConferencia> Origem, IReadOnlyList<ItemDaListaDaAnaliseDto> Itens)
{
    /// <summary>A lista do cadastro que a unidade escolheu; nula na lista do edital.</summary>
    [JsonRequired]
    public Guid? ListaId { get; init; }

    /// <summary>O código da lista no momento da escolha; nulo na lista do edital.</summary>
    [JsonRequired]
    public string? Codigo { get; init; }

    /// <summary>O nome da lista no momento da escolha; nulo na lista do edital.</summary>
    [JsonRequired]
    public string? Nome { get; init; }

    /// <summary>Quando a unidade escolheu; nulo na lista do edital.</summary>
    [JsonRequired]
    public DateTimeOffset? EscolhidaEm { get; init; }

    /// <summary>O nome de quem escolheu; nulo na lista do edital e quando o nome não foi informado.</summary>
    [JsonRequired]
    public string? EscolhidaPorNome { get; init; }
}

/// <summary>Um item da lista de conferência de uma análise.</summary>
/// <param name="Chave">O identificador do item dentro da lista.</param>
/// <param name="Texto">O que se confere.</param>
public sealed record ItemDaListaDaAnaliseDto(string Chave, string Texto);
