namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum FuncaoNaBanca
{
    [CodigoDeContrato("PRESIDENCIA", "Presidência")]
    Presidencia = 1,
    [CodigoDeContrato("VICE_PRESIDENCIA", "Vice-presidência")]
    VicePresidencia,
    [CodigoDeContrato("INTEGRANTE", "Integrante")]
    Integrante,
}
