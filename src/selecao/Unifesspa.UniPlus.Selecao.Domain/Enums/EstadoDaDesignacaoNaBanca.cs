namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum EstadoDaDesignacaoNaBanca
{
    [CodigoDeContrato("EM_MONTAGEM", "Em montagem")]
    EmMontagem = 1,
    [CodigoDeContrato("DESIGNADA", "Designada")]
    Designada,
    [CodigoDeContrato("REVOGADA", "Revogada")]
    Revogada,
}
