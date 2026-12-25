namespace Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;

public sealed record QuantidadeNaSituacaoDto(CodigoComRotulo<SituacaoNaAnalise> Situacao, int Quantidade);

/// <param name="Codigo">O código do tipo de deficiência.</param>
/// <param name="Nome">O nome dele no edital.</param>
public sealed record TipoDeDeficienciaNaAnaliseDto(string Codigo, string Nome);

/// <summary>Quantas pessoas convocadas há em cada situação de uma análise, e o que os filtros da relação oferecem.</summary>
public sealed record ResumoDasConvocacoesDaAnaliseDto
{
    /// <summary>A soma das quantidades.</summary>
    public required int Total { get; init; }

    /// <summary>Todas as situações, inclusive as sem ninguém.</summary>
    public required IReadOnlyList<QuantidadeNaSituacaoDto> Situacoes { get; init; }

    public required IReadOnlyList<ChamadaDaConvocacaoDto> Chamadas { get; init; }

    public required IReadOnlyList<BancaDaConvocacaoDto> Bancas { get; init; }

    public required IReadOnlyList<ModalidadeNaAnaliseDto> Modalidades { get; init; }

    public required IReadOnlyList<string> Cursos { get; init; }

    public required IReadOnlyList<string> CidadesDoLocalDeOferta { get; init; }

    /// <summary>Só vem na avaliação biopsicossocial.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<TipoDeDeficienciaNaAnaliseDto>? TiposDeDeficiencia { get; init; }
}
