namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum SituacaoDosPeriodosDaBanca
{
    [CodigoDeContrato("COMPLETA", "Completa em todos os períodos")]
    Completa = 1,
    [CodigoDeContrato("COM_FALTAS", "Faltam pessoas em algum período")]
    ComFaltas,
    [CodigoDeContrato("SEM_PERIODO_INFORMADO", "Sem período informado")]
    SemPeriodoInformado,
}
