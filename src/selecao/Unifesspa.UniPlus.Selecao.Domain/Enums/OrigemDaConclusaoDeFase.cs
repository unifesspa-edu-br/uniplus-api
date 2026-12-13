namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum OrigemDaConclusaoDeFase
{
    [CodigoDeContrato("ENVIO", "Envio")]
    Envio = 1,

    [CodigoDeContrato("RETIFICACAO", "Retificação")]
    Retificacao = 2,
}
