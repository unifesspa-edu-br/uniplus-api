namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using System.ComponentModel;

using Controllers;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// Corpo de <see cref="ProcessoSeletivoEtapasEVagasController.DefinirOpcoesDoDado"/> — as opções na ordem de
/// exibição e as quantidades mínima e máxima de escolhas; o processo e o dado vêm da rota. A lista ausente ou
/// nula é recusada (422). O pedido substitui a configuração inteira: a quantidade omitida deixa de existir.
/// </summary>
public sealed record DefinirOpcoesDoDadoRequest(
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    IReadOnlyList<OpcaoDoDadoRequest>? Opcoes,
    [property: Description("Opcional; quantidade mínima de opções que o candidato escolhe. Omitida, fica sem configuração.")]
    int? QuantidadeMinimaDeEscolhas = null,
    [property: Description("Opcional; quantidade máxima de opções que o candidato escolhe. Omitida, fica sem configuração.")]
    int? QuantidadeMaximaDeEscolhas = null);

/// <summary>Uma opção do dado: o código que a resposta cita e o rótulo exibido ao candidato.</summary>
public sealed record OpcaoDoDadoRequest(
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? Codigo,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? Rotulo);
