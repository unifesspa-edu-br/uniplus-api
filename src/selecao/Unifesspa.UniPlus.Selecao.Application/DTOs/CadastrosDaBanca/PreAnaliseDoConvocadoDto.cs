namespace Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Uma pré-análise da pessoa convocada, vista por quem conduz a banca de análise.</summary>
/// <param name="PreAnaliseId">O identificador da pré-análise.</param>
/// <param name="BancaNome">O nome da banca que fez a pré-análise, para distinguir uma da outra; não identifica a pessoa que a fez.</param>
/// <param name="ETag">A versão lida, a informar no <c>If-Match</c> da devolução.</param>
/// <param name="ImpedimentosDaDevolucao">O que a devolução recusaria agora.</param>
/// <param name="Formularios">Todos os formulários que a pré-análise confere.</param>
public sealed record PreAnaliseDoConvocadoDto(
    Guid PreAnaliseId,
    string BancaNome,
    string ETag,
    IReadOnlyList<ImpedimentoDoAtoDto> ImpedimentosDaDevolucao,
    IReadOnlyList<FormularioDaDevolucaoDto> Formularios)
{
    /// <summary>Se a devolução seria aceita agora.</summary>
    public bool PodeDevolver => ImpedimentosDaDevolucao.Count == 0;

    /// <summary>
    /// Só vem <c>CONCLUIDA</c>. Ausente sem conclusão em vigor: antes de concluir, na revisão do reenvio e depois da devolução.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [AceitaCodigosDe<SituacaoDaPreAnalise>]
    public string? Situacao { get; init; }

    /// <summary>O instante da conclusão em vigor; ausente sem ela.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTimeOffset? ConcluidaEm { get; init; }
}

/// <param name="FormularioCodigo">O código do formulário.</param>
/// <param name="Titulo">O título dele no edital que a chamada segue.</param>
/// <param name="FimDoPrazo">O fim do prazo de envio deste formulário, com a prorrogação; ausente quando não há fim declarado.</param>
/// <param name="PrazoEncerrado">Se o prazo de envio deste formulário já terminou.</param>
/// <param name="NovoEnvioBloqueadoSeDevolvida">
/// Se, devolvida a pré-análise, a pessoa candidata fica sem poder enviar de novo este formulário até a nova conclusão.
/// </param>
public sealed record FormularioDaDevolucaoDto(
    string FormularioCodigo,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Titulo,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTimeOffset? FimDoPrazo,
    bool PrazoEncerrado,
    bool NovoEnvioBloqueadoSeDevolvida);
