namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum ResultadoDaDecisaoDaHomologacao
{
    [CodigoDeContrato("DEFERIDA", "Deferida")]
    Deferida = 1,
    [CodigoDeContrato("INDEFERIDA", "Indeferida")]
    Indeferida = 2,
}
