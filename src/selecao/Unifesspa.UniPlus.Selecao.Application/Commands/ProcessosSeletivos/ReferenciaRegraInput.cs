namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using System.ComponentModel;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// A regra do catálogo que o pedido referencia, pela identidade: código e versão. A leitura devolve a mesma referência com
/// o resumo da regra, e a escrita lê dela só o código e a versão.
/// </summary>
/// <param name="Codigo">Código da regra no catálogo de regras.</param>
/// <param name="Versao">Versão da regra no catálogo de regras.</param>
public sealed record ReferenciaRegraInput(
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? Codigo,
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? Versao);
