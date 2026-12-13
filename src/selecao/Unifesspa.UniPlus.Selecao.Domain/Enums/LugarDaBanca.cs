namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum LugarDaBanca
{
    [CodigoDeContrato("FASE", "Fase")]
    Fase = 1,

    [CodigoDeContrato("ETAPA", "Etapa")]
    Etapa = 2,
}
