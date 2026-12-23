namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Em que ponto está a pré-análise do cadastro depois de concluída a primeira vez.</summary>
public enum SituacaoDaPreAnalise
{
    [CodigoDeContrato("CONCLUIDA", "Concluída")]
    Concluida = 1,

    [CodigoDeContrato("REABERTA", "Reaberta")]
    Reaberta = 2,
}
