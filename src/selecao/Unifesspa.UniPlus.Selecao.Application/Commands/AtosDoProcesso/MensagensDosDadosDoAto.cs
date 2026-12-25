namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Domain.Entities;

/// <summary>O que se responde a quem informa, em qualquer pedido de publicação de ato, um valor que o registro não guarda.</summary>
internal static class MensagensDosDadosDoAto
{
    public static readonly string NumeroAcimaDoLimite = $"Número do ato deve ter no máximo {AtoDoProcesso.NumeroMaxLength} caracteres.";

    public static readonly string AssinanteAcimaDoLimite = $"Assinante deve ter no máximo {AtoDoProcesso.AssinanteMaxLength} caracteres.";

    public const string DataInvalida = "Data do ato declarada pelo documento é inválida.";
}
