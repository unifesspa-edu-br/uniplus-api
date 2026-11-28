namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Kernel.Results;

/// <summary>
/// A recusa do campo verdadeiro ou falso que o pedido não informou. Só o valor informado, inclusive falso, vale: o silêncio
/// não pode significar uma escolha que quem grava não fez. A recusa nunca interrompe as demais conferências do pedido.
/// </summary>
internal static class RecusaDoBooleanoAusente
{
    internal static FieldError? De(bool? valor, string campo, string mensagem) =>
        valor is null
            ? new FieldError(campo, new DomainError(CodigosDeValidacao.Obrigatorio, mensagem))
            : null;
}
