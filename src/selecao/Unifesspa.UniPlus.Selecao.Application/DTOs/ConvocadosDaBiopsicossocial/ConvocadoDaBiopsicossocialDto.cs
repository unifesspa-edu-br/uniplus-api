namespace Unifesspa.UniPlus.Selecao.Application.DTOs.ConvocadosDaBiopsicossocial;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;

/// <summary>As chamadas que têm convocados para a avaliação biopsicossocial, na ordem do número; vazia quando não há nenhuma.</summary>
public sealed record ChamadasDaBiopsicossocialDto(IReadOnlyList<ChamadaDaConvocacaoDto> Chamadas);

/// <summary>Uma pessoa convocada para a avaliação biopsicossocial.</summary>
public sealed record ConvocadoDaBiopsicossocialDto
{
    public required Guid ConvocacaoId { get; init; }

    public required string NumeroInscricao { get; init; }

    /// <summary>O nome de exibição, o social quando a pessoa o prefere; ausente quando a inscrição não tem nome.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Nome { get; init; }

    /// <summary>A modalidade em que a pessoa foi convocada.</summary>
    public required ModalidadeNaAnaliseDto Modalidade { get; init; }

    /// <summary>Os tipos de deficiência informados na inscrição; vazia quando nada foi informado.</summary>
    public required IReadOnlyList<TipoDeDeficienciaNaAnaliseDto> Deficiencias { get; init; }

    // Dado protegido: não sai na impressão padrão.
    public override string ToString() => nameof(ConvocadoDaBiopsicossocialDto);
}

/// <param name="Codigo">O código do tipo de deficiência.</param>
/// <param name="Nome">O nome dele no edital.</param>
/// <param name="Quantidade">Quantas pessoas o informaram; quem informou mais de um tipo conta em cada um.</param>
public sealed record QuantidadePorDeficienciaDto(string Codigo, string Nome, int Quantidade);

/// <summary>As quantidades da chamada inteira, que não seguem filtro nem busca, e as opções dos filtros da relação.</summary>
/// <param name="TotalDePessoas">Quem passa pela avaliação, cada pessoa uma vez, tenha ou não informado deficiência.</param>
/// <param name="TotaisPorDeficiencia">Todos os tipos do edital, inclusive os que ninguém informou.</param>
/// <param name="Modalidades">As modalidades do edital que passam pela avaliação.</param>
public sealed record ResumoDosConvocadosDaBiopsicossocialDto(int TotalDePessoas,
    IReadOnlyList<QuantidadePorDeficienciaDto> TotaisPorDeficiencia, IReadOnlyList<ModalidadeNaAnaliseDto> Modalidades);
