namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using System.ComponentModel;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// O prazo da manifestação de interesse de uma chamada. O corpo substitui o prazo inteiro: as duas datas são obrigatórias,
/// e a que falta é recusada junto das demais recusas.
/// </summary>
public sealed record DefinirPrazoDaManifestacaoRequest(
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422). O instante já faz parte do prazo.")]
    DateTimeOffset? Inicio,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422). A data-limite; o instante ainda faz parte do prazo.")]
    DateTimeOffset? Fim);
