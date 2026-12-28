namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Regras.Enums;

/// <summary>Um julgamento sem decisão e sem banca, com o que a relação para a unidade precisa. Não traz o que a pessoa escreveu.</summary>
public sealed record RecursoQueAguardaBanca : ILinhaIdentificada
{
    public Guid IdDaLinha => JulgamentoId;

    public required Guid JulgamentoId { get; init; }

    public required Guid InscricaoId { get; init; }

    /// <summary>A chamada da decisão contestada; nula quando a decisão não é de uma chamada.</summary>
    public required Guid? ChamadaId { get; init; }

    public required Guid? TipoFaseOrigemId { get; init; }

    public required Guid? EtapaProcessoId { get; init; }

    public required TipoMotivoDeDecisao TipoDeDecisao { get; init; }

    /// <summary>Quando a pessoa apresentou o primeiro dos recursos reunidos no julgamento.</summary>
    public required DateTimeOffset ApresentadoEm { get; init; }

    // Dado protegido: não sai na impressão padrão.
    public override string ToString() => nameof(RecursoQueAguardaBanca);
}
