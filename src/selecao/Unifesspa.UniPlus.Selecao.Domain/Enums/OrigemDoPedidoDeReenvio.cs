namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Quem pediu o reenvio à pessoa.</summary>
public enum OrigemDoPedidoDeReenvio
{
    [CodigoDeContrato("PRE_ANALISE", "Pré-análise")]
    PreAnalise = 1,
}
