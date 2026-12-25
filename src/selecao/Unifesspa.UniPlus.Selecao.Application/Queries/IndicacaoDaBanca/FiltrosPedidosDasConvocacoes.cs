namespace Unifesspa.UniPlus.Selecao.Application.Queries.IndicacaoDaBanca;

/// <summary>Os filtros das pessoas de uma análise, como foram pedidos; o que não vier não filtra.</summary>
public sealed record FiltrosPedidosDasConvocacoes
{
    public Guid? AnaliseId { get; init; }

    public Guid? ChamadaId { get; init; }

    public string? Situacao { get; init; }

    public Guid? BancaId { get; init; }

    public string? Modalidade { get; init; }

    public string? Curso { get; init; }

    public string? CidadeDoLocalDeOferta { get; init; }

    public string? TipoDeDeficiencia { get; init; }

    /// <summary>Trecho do número da inscrição ou palavras do nome.</summary>
    public string? Busca { get; init; }

    // Dado protegido: não sai na impressão padrão.
    public override string ToString() => nameof(FiltrosPedidosDasConvocacoes);
}
