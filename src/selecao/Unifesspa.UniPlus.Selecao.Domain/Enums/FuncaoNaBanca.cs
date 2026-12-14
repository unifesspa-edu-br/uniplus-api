namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum FuncaoNaBanca
{
    [CodigoDeContrato("PRESIDENCIA", "Presidencia", Descricao = "Presidência")]
    Presidencia = 1,
    [CodigoDeContrato("VICE_PRESIDENCIA", "VicePresidencia", Descricao = "Vice-presidência")]
    VicePresidencia,
    [CodigoDeContrato("INTEGRANTE", "Integrante", Descricao = "Integrante")]
    Integrante,
}
