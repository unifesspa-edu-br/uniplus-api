namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum SituacaoDoPreenchimento
{
    [CodigoDeContrato("RASCUNHO", "Rascunho")]
    Rascunho = 1,

    [CodigoDeContrato("ENVIADO", "Enviado")]
    Enviado = 2,

}
