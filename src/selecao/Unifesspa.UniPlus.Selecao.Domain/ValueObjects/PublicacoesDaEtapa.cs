namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Entities;

using Enums;

/// <summary>
/// O que a etapa publica e os períodos recursais que ela
/// abre. É entrada de vida curta, superficialmente imutável: carrega as instâncias de
/// <see cref="ProdutoDaEtapa"/> e <see cref="RecursoDaEtapa"/> e nunca é guardada pela declaração da etapa.
/// </summary>
/// <param name="TiposDeDecisao">Os tipos de decisão que a etapa declara produzir, como chegaram.</param>
/// <param name="RegraDeDivisaoDeVotos">Como a etapa resolve a divisão de votos, já conferida; ausente é o comportamento anterior.</param>
public sealed record PublicacoesDaEtapa(
    IReadOnlyList<ProdutoDaEtapa> Produtos,
    IReadOnlyList<RecursoDaEtapa> Recursos,
    IReadOnlyList<string?>? TiposDeDecisao = null,
    RegraDeDivisaoDeVotos? RegraDeDivisaoDeVotos = null);
