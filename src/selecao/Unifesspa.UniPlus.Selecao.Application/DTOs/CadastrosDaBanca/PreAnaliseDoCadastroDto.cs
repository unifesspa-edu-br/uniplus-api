namespace Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;

using System.Text.Json.Serialization;

/// <summary>O que a banca de pré-análise usa para pedir reenvio.</summary>
/// <param name="Formularios">Os que a banca confere e a pessoa já enviou nesta convocação.</param>
/// <param name="Motivos">Os motivos a escolher no pedido e no parecer preliminar; vazio quando o edital não traz nenhum.</param>
public sealed record PreAnaliseDoCadastroDto(
    IReadOnlyList<FormularioDaPreAnaliseDto> Formularios, IReadOnlyList<MotivoDaPreAnaliseDto> Motivos)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTimeOffset? ConcluidaEm { get; init; }

    /// <summary>A pessoa enviou de novo um formulário da banca depois da conclusão.</summary>
    public bool TemReenvioParaRever { get; init; }

    public IReadOnlyList<ImpedimentoDaPreAnaliseDto> ImpedimentosDaConclusao { get; init; } = [];

    public bool PodeConcluir => ImpedimentosDaConclusao.Count == 0;

    public IReadOnlyList<ImpedimentoDaPreAnaliseDto> ImpedimentosDaReabertura { get; init; } = [];

    public bool PodeReabrir => ImpedimentosDaReabertura.Count == 0;
}

public sealed record ImpedimentoDaPreAnaliseDto(string Codigo, string Mensagem);

public sealed record FormularioDaPreAnaliseDto(
    string FormularioCodigo,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Titulo,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTimeOffset? FimDoPrazo,
    bool PrazoEncerrado);

public sealed record MotivoDaPreAnaliseDto(Guid MotivoId, string Codigo, string Descricao);

/// <summary>O pedido de reenvio salvo no rascunho, de um documento (pela exigência) ou de um dado (pelo código).</summary>
public sealed record PedidoDoRascunhoDto(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? ExigenciaId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? DadoCodigo,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? OcorrenciaId,
    string FormularioCodigo,
    Guid MotivoId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Explicacao,
    bool PrazoEncerrado)
{
    public override string ToString() => nameof(PedidoDoRascunhoDto);
}

public sealed record ParecerPreliminarDoRascunhoDto(
    Guid MotivoId, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Texto)
{
    public override string ToString() => nameof(ParecerPreliminarDoRascunhoDto);
}
